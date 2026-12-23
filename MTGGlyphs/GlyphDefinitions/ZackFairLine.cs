namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Zack Fair, held whole with what it means.</summary>
/// <exampledoc>Zack Fair</exampledoc>
[WholeLine]
public class ZackFairLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}, sacrifice ", Nib.This, ": target creature you control gains indestructible until end of turn. put ", Nib.This, "'s counters on that creature and attach an equipment that was attached to ", Nib.This, " to that creature"];

    // Its counters as it was sacrificed, and one equipment attached to it then (GameState.AttachedAsItLeft), onto the target.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{1}"]), new Ir.ActionCost(new Ir.Sacrifice(You, ThisCard))],
        Steps(
            new Ir.Pump(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], Controller: YouControl), Binding: "#2"),
                Keywords: [new("Indestructible")],
                Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.PutCounters(new Ir.Reference("#2", "that creature"), new(null, new Ir.Special("All"))),
            new Ir.Attach(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([new("Equipment", "ArtifactType")], With: [new Ir.Related(Ir.Relation.AttachedTo, ThisCard)])),
                new Ir.Reference("#2", "that creature"))));
}
