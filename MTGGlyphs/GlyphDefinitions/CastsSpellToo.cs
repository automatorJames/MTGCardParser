namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The same player casting a spell, as the second of two events: (you play a land from exile or) "cast a spell from exile".</summary>
/// <exampledoc>Pia Nalaar, Consul of Revival</exampledoc>
/// <examplecapture>cast a spell from exile</examplecapture>
[Dependent]
public class CastsSpellToo : Glyph
{
    public override Nib[] Nibs => [Prop(Verb), Prop(Spell), Prop(Narrowed)];

    public CastVerb Verb { get; set; }

    public IndefiniteSpell Spell { get; set; }

    public SpellNarrowing Narrowed { get; set; }
}
