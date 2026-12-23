namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Olag, Ludevic's Hubris, held whole with what it means.</summary>
/// <exampledoc>Olag, Ludevic's Hubris</exampledoc>
[WholeLine]
public class OlagLudevicsHubrisLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as this creature transforms into ", Nib.This, ", it becomes a copy of a creature card exiled with it, except its name is ", Nib.This, ", it's 4/4, and it's a legendary blue and black zombie in addition to its other colors and types. put a number of +1/+1 counters on olag equal to the number of creature cards exiled with it"];

    // As it transforms, Olag becomes a 4/4 legendary blue and black zombie copy of a creature card exiled with it, with a counter for each.
    public Ir.IrNode Means => new Ir.EffectLine(
        new Ir.AsThisTransforms(
            Steps(
                new Ir.BecomeCopy(
                    ThisCard,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Creature],
                            With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)],
                            Zone: new("Exile"))),
                    "Becomes",
                    Exceptions: [
                        new Ir.KeepsName(),
                        new Ir.Animate(new Ir.Reference(null, "it"), 4, 4, ["Blue", "Black"], ["Zombie"], InAddition: true),
                        new Ir.BecomesAspect(new Ir.Reference(null, "it"), [Supertype.Legendary], true)]),
                new Ir.PutCounters(
                    ThisCard,
                    new(
                        "+1/+1",
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new(
                                    [Ir.ObjectKind.Card],
                                    [CardType.Creature],
                                    With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)]),
                                Binding: "#1")))))));
}
