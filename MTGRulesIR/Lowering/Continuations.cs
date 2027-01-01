using System.Text.RegularExpressions;

namespace MTGRulesIR.Lowering;

/// <summary>
/// Sentences that go on about what the ability before them made, moved or chose, which read alone look like an
/// ability of the card's own: "create a 1/1 eldrazi scion creature token. it has 'sacrifice this token: add {c}'"
/// (the card itself would have the ability), "tap target creature. it doesn't untap during its controller's next
/// untap step" (a static about nothing), "put that card onto the battlefield. that creature gains haste. sacrifice it
/// at the beginning of the next end step" (the card would sacrifice itself at every end step). They are steps of the
/// ability before them.
/// </summary>
public static class Continuations
{
    /// <summary>What the step before made: the tokens created.</summary>
    static readonly ObjectSelector _thoseMade = new(Quantifier.Those, new ObjectFilter());

    static readonly Regex _itOrThem = new(@"\b(it|them)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    static readonly Regex _this = new(@"\bthis\b|\{this\}", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>The effect of an ability that does something as it resolves; null for any other.</summary>
    static Effect EffectOf(Ability ability) =>
        ability switch
        {
            TriggeredAbility triggered => triggered.Effect,
            ActivatedAbility activated => activated.Effect,
            LoyaltyAbility loyalty => loyalty.Effect,
            // ("Domain — {7}{G}: return this card …. It gains "if this permanent would leave the battlefield, exile it …"", Llanowar Greenwidow.)
            LabeledAbility labeled => EffectOf(labeled.Ability),
            FlavorAbility flavor => EffectOf(flavor.Ability),
            _ => null,
        };

    static Ability WithEffect(Ability ability, Effect effect) =>
        ability switch
        {
            TriggeredAbility triggered => triggered with { Effect = effect },
            ActivatedAbility activated => activated with { Effect = effect },
            LoyaltyAbility loyalty => loyalty with { Effect = effect },
            LabeledAbility labeled => labeled with { Ability = WithEffect(labeled.Ability, effect) },
            FlavorAbility flavor => flavor with { Ability = WithEffect(flavor.Ability, effect) },
            _ => null,
        };

    /// <summary>The last thing an effect does, through "you may" and "if … ,".</summary>
    static Effect LastStep(Effect effect) =>
        effect switch
        {
            Sequence { Steps: [.., var last] } => LastStep(last),
            Optional { Effect: { } inner } => LastStep(inner),
            Conditional { Then: { } then, Else: null } => LastStep(then),
            _ => effect,
        };

    /// <summary>What a continuous effect is about: its objects, or those of the first of its steps.</summary>
    static (bool Has, Selector Objects) NamedBy(Effect effect)
    {
        if (effect is Sequence { Steps: [var first, ..] })
            return NamedBy(first);
        var property = effect.GetType().GetProperty("Objects");
        return property is null ? (false, null) : (true, property.GetValue(effect) as Selector);
    }

    /// <summary><paramref name="effect"/> (each of its steps) about <paramref name="objects"/> where it was about this permanent or a word.</summary>
    static Effect About(Effect effect, Selector objects)
    {
        if (effect is Sequence sequence)
            return sequence with { Steps = sequence.Steps.Select(step => About(step, objects)).ToList() };
        if (effect.GetType().GetProperty("Objects") is not { CanWrite: true } property || property.GetValue(effect) is not (null or Self or Reference))
            return effect;
        var copy = (Effect)effect.GetType().GetMethod("<Clone>$")!.Invoke(effect, null);
        property.SetValue(copy, objects);
        return copy;
    }

    /// <summary>
    /// The ability <paramref name="before"/> with the continuous effect <paramref name="stated"/> after it as one of its
    /// steps (or, for what a token it creates has, as part of the token), where the sentence <paramref name="text"/> is
    /// about what that ability did; null where the sentence stands on its own.
    /// </summary>
    public static Ability Stated(Ability before, Effect stated, string text, Func<Ability, Effect, Ability> then)
    {
        if (EffectOf(before) is not { } effect)
            return null;
        var (has, named) = NamedBy(stated);
        if (!has)
            return null;
        var sentence = text?.TrimStart() ?? "";
        bool Starts(params string[] words) => words.Any(word => sentence.StartsWith(word, StringComparison.OrdinalIgnoreCase));
        var pronoun = Starts("it ", "it's ", "they ", "they're ");
        var word = pronoun || Starts("that ", "those ", "each of those ", "each of them ", "the creature ", "the token");
        var made = LastStep(effect) as CreateTokens;

        // "Create a 1/1 … token. It has '…'": the token is made with the ability.
        if (stated is GrantAbility { Ability: { } given } grant && named is null or Self or Reference or ObjectSelector { Quantifier: Quantifier.Those } && word && made is { Token: TokenSpec spec })
        {
            var with = made with
            {
                Token = spec with
                {
                    Abilities = [.. spec.Abilities ?? [], given],
                    Keywords = grant.Alongside is { Count: > 0 } alongside ? [.. spec.Keywords ?? [], .. alongside] : spec.Keywords,
                },
            };
            return WithEffect(before, (Effect)SelfReferenceRepair.Rewrite(effect, node => ReferenceEquals(node, made) ? with : node));
        }

        // "… onto the battlefield. It gains haste": the card put there, where the lowering took "it" for this permanent.
        // "Return it to the battlefield under its owner's control at the beginning of your next upkeep. It gains haste" (Obzedat, Ghost Council),
        // "return her to the battlefield …. She loses all abilities and gains haste" (Hellcat): from that return on, as part of it.
        if (named is null or Self && Starts("it ", "he ", "she ") && !sentence.Contains('"') && LastStep(effect) is var last
            && (last is Delayed { Effect: { } later } ? later : last) is ChangeZone { To.Zone: "Battlefield", Objects: Self } back)
            return WithEffect(before, (Effect)SelfReferenceRepair.Rewrite(effect, node => ReferenceEquals(node, back) ? new Sequence([back, .. About(stated, _thoseMade) is var its && its is Sequence several ? several.Steps : [its]]) : node));
        var moved = NodeWalker.Nodes(effect).OfType<ChangeZone>().Any(x => x.To?.Zone == "Battlefield" && x.Objects is not (null or Self));
        var step = named switch
        {
            // "Create a token that's a copy of target creature. It gains haste": the token, not the creature copied.
            _ when made is not null && word && named is null or Self or Reference or ObjectSelector { Quantifier: Quantifier.Those } => About(stated, _thoseMade),
            Reference or ObjectSelector { Quantifier: Quantifier.Those } => stated,
            null or Self when pronoun && moved => About(stated, _thoseMade),
            // "Put seven +1/+1 counters on this artifact. It becomes a 0/0 spirit creature in addition to its other types."
            null or Self when pronoun && stated is Animate or BecomesAspect => stated,
            // "This creature doesn't untap during your next untap step": the next one after the ability, not every one.
            _ when stated is DoesntUntap { Step.Next: true, If: null } => stated,
            _ => null,
        };
        return step is null ? null : then(before, step);
    }

    /// <summary>
    /// The ability <paramref name="before"/> with "at the beginning of the next end step, sacrifice it" after it as a
    /// delayed trigger it sets up; null where <paramref name="later"/> is no such sentence.
    /// </summary>
    public static Ability Later(Ability before, Ability later, string text, Func<Ability, Effect, Ability> then)
    {
        if (EffectOf(before) is not { } earlier)
            return null;
        // A token's departure is watched by the ability that made it (Ugin, the Ineffable's +1).
        if (LastStep(earlier) is CreateTokens && later is TriggeredAbility
            {
                Trigger: ObjectEvent { Subject: ObjectSelector { Quantifier: Quantifier.Those, Filter.Kinds: [{ Value: "Token" }] }, Events: ["LeavesTheBattlefield"] } tokenLeaves,
                If: null, Effect: { } onLeaving,
            })
        {
            var whenTokenLeaves = tokenLeaves with { Subject = new Reference(null, "that token") };
            if (earlier is Sequence sequence && onLeaving is ChangeZone
                {
                    Objects: ObjectSelector { Quantifier: Quantifier.Those, Filter: { } returningFilter } returning,
                } move && returningFilter.With?.Any(x => x is Related { Relation: Relation.ExiledWith, To: Self }) == true
                && sequence.Steps.OfType<Exile>().LastOrDefault() is { Objects: ObjectSelector { Quantifier: not Quantifier.Target } exiled } exile)
            {
                var binding = exiled.Binding ?? "#exiled-for-token";
                var capture = exile with { Objects = exiled with { Binding = binding } };
                var capturedCard = new Related(Relation.Is, new Reference(binding, "the exiled card"));
                onLeaving = move with { Objects = returning with
                    { Quantifier = Quantifier.All, Filter = returningFilter with { Zone = new ZoneRef("Exile"), With = [.. returningFilter.With, capturedCard] } } };
                before = WithEffect(before, sequence with { Steps = sequence.Steps.Select(x => ReferenceEquals(x, exile) ? capture : x).ToList() });
            }
            return then(before, new Delayed(whenTokenLeaves, onLeaving));
        }
        if (later is not TriggeredAbility { Trigger: PhaseEvent { At.Next: true } when, If: null, Effect: { } effect })
            return null;
        if (text is null || text.TrimStart().StartsWith("until ", StringComparison.OrdinalIgnoreCase))
            return null;
        // "Sacrifice it", "exile them": what the ability made or moved, where the lowering took the word for this permanent.
        if (_itOrThem.IsMatch(text) && !_this.IsMatch(text))
            effect = (Effect)SelfReferenceRepair.Rewrite(effect, node =>
            {
                if (node is not Effect || node.GetType().GetProperty("Objects") is not { CanWrite: true } property || property.GetValue(node) is not Self)
                    return node;
                var copy = (IrNode)node.GetType().GetMethod("<Clone>$")!.Invoke(node, null);
                property.SetValue(copy, _thoseMade);
                return copy;
            });
        return then(before, new Delayed(when, effect));
    }
}
