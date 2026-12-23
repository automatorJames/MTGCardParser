namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Donald Blake, Guise of Thor, held whole with what it means.</summary>
/// <exampledoc>Donald Blake, Guise of Thor</exampledoc>
[WholeLine]
public class DonaldBlakeGuiseOfThorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["power-up — {4}{w}{w}: put two +1/+1 counters and a flying counter on donald blake. he becomes a god warrior hero. (he loses all other creature types. activate each power-up ability only once. reduce the cost by his mana cost if he entered this turn"];

    // "He becomes a god warrior hero" is part of what the power-up does, a step after the counters, not a static of the card.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.LabeledAbility(
                "PowerUp",
                new Ir.ActivatedAbility(
                    [new Ir.PayMana(["{4}", "{w}", "{w}"])],
                    Steps(
                        new Ir.PutCounters(ThisCard, new("+1/+1", 2)),
                        new Ir.PutCounters(ThisCard, new("flying", 1)),
                        new Ir.Animate(ThisCard, Subtypes: ["God", "Warrior", "Hero"])))),
            new Ir.ActivationLimits([new("Once")])]);
}
