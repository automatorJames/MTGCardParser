namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Suppression Ray, held whole with what it means.</summary>
/// <exampledoc>Suppression Ray // Orderly Plaza</exampledoc>
[WholeLine]
public class SuppressionRayLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["tap all creatures target player controls. you may pay any amount of {e}. if you do, choose up to that many creatures tapped this way. put a stun counter on each of them. (if a permanent with a stun counter would become untapped, remove one from it instead"];

    // As Die Young pays. Those tapped already aren't tapped this way.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Tap(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], [TapState.Untapped], new(new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"))),
                    Binding: "#2")),
            new Ir.PayCost(new Ir.PayAnyAmount("Energy"), You),
            new Ir.PutCounters(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([CardType.Creature], With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#2", "them"))]),
                    new Ir.Special("ThatMany"),
                    true),
                new("stun", 1))));
}
