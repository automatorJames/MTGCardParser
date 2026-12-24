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
}
