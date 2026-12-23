namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Lightning Storm, held whole with what it means.</summary>
/// <exampledoc>Lightning Storm</exampledoc>
[WholeLine]
public class LightningStormLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["discard a land card: put two charge counters on ", Nib.This, ". you may choose a new target for it. any player may activate this ability but only if ", Nib.This, " is on the stack"];

    // Any player may discard a land card while this is on the stack: two charge counters on it, and they may choose a new target for it.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.ActionCost(new Ir.Discard(You, 1, new(Qualifiers: [CardType.Land])))],
                Steps(new Ir.PutCounters(ThisCard, new("charge", 2)), new Ir.Optional(new Ir.ChangeTargets(ThisCard), You))),
            new Ir.ActivationLimits([new("AnyPlayer"), new("OnlyWhileOnStack")])]);
}
