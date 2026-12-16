using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using MTGDuel.Server.Views;
using MTGEngine.Core;
using MTGRulesIR.Model;

namespace MTGDuel.Server.Logs;

/// <summary>
/// JSON for the game log. Events are written with a "$type" and their fields, but compactly: ids as numbers, a card
/// as its name, a game object as its identity and place, a stack item as its summary, an IR node as its kind (the
/// rules are in rules.jsonl). Enough to read and train on; replaying runs the engine again from the decisions.
/// </summary>
public static class EventJson
{
    public static readonly JsonSerializerOptions Options = Create();

    static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            IncludeFields = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            ReferenceHandler = ReferenceHandler.IgnoreCycles,
        };
        options.Converters.Add(new JsonStringEnumConverter());
        options.Converters.Add(new ObjectIdConverter());
        options.Converters.Add(new PlayerIdConverter());
        options.Converters.Add(new CardConverter());
        options.Converters.Add(new GameObjectConverter());
        options.Converters.Add(new StackItemConverter());
        options.Converters.Add(new IrNodeConverterFactory());
        return options;
    }

    public static JsonNode Event(GameEvent e)
    {
        try
        {
            var node = JsonSerializer.SerializeToNode(e, e.GetType(), Options) as JsonObject ?? [];
            var typed = new JsonObject { ["$type"] = e.GetType().Name };
            foreach (var (key, value) in node.ToList())
            {
                node.Remove(key);
                typed[key] = value;
            }
            return typed;
        }
        catch (Exception ex)
        {
            return new JsonObject { ["$type"] = e.GetType().Name, ["error"] = ex.Message };
        }
    }

    sealed class ObjectIdConverter : JsonConverter<ObjectId>
    {
        public override ObjectId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => new(reader.GetInt32());
        public override void Write(Utf8JsonWriter writer, ObjectId value, JsonSerializerOptions options) => writer.WriteNumberValue(value.Value);

        // As a dictionary key (AttackersDeclared's Targets: each attacker's defender).
        public override ObjectId ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => new(int.Parse(reader.GetString()!, System.Globalization.CultureInfo.InvariantCulture));
        public override void WriteAsPropertyName(Utf8JsonWriter writer, ObjectId value, JsonSerializerOptions options) => writer.WritePropertyName(value.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    sealed class PlayerIdConverter : JsonConverter<PlayerId>
    {
        public override PlayerId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => new(reader.GetInt32());
        public override void Write(Utf8JsonWriter writer, PlayerId value, JsonSerializerOptions options) => writer.WriteNumberValue(value.Value);

        public override PlayerId ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => new(int.Parse(reader.GetString()!, System.Globalization.CultureInfo.InvariantCulture));
        public override void WriteAsPropertyName(Utf8JsonWriter writer, PlayerId value, JsonSerializerOptions options) => writer.WritePropertyName(value.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    sealed class CardConverter : JsonConverter<CardDefinition>
    {
        public override CardDefinition Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, CardDefinition value, JsonSerializerOptions options) => writer.WriteStringValue(value.Name);
    }

    sealed class GameObjectConverter : JsonConverter<GameObject>
    {
        public override GameObject Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => throw new NotSupportedException();

        public override void Write(Utf8JsonWriter writer, GameObject value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteNumber("id", value.Id.Value);
            writer.WriteString("card", value.Card.Name);
            writer.WriteNumber("owner", value.Owner.Value);
            writer.WriteNumber("controller", value.Controller.Value);
            writer.WriteString("zone", value.Zone.ToString());
            if (value.IsToken)
                writer.WriteBoolean("token", true);
            if (value.FaceDown)
                writer.WriteBoolean("faceDown", true);
            writer.WriteEndObject();
        }
    }

    sealed class StackItemConverter : JsonConverter<StackItem>
    {
        public override StackItem Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => throw new NotSupportedException();

        public override void Write(Utf8JsonWriter writer, StackItem value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            writer.WriteNumber("id", value.Id);
            writer.WriteNumber("controller", value.Controller.Value);
            writer.WriteString("kind", value.Kind.ToString());
            if (value.Source is { } source)
                writer.WriteNumber("source", source.Value);
            if (value.Spell is { } spell)
                writer.WriteNumber("spell", spell.Value);
            if (value.Description is { } description)
                writer.WriteString("text", description);
            if (value.X != 0)
                writer.WriteNumber("x", value.X);
            writer.WritePropertyName("targets");
            JsonSerializer.Serialize(writer, value.Targets.Select(ViewProjector.Target), options);
            writer.WriteEndObject();
        }
    }

    sealed class IrNodeConverterFactory : JsonConverterFactory
    {
        public override bool CanConvert(Type typeToConvert) => typeof(IrNode).IsAssignableFrom(typeToConvert);
        public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
            (JsonConverter)Activator.CreateInstance(typeof(IrNodeConverter<>).MakeGenericType(typeToConvert));
    }

    sealed class IrNodeConverter<T> : JsonConverter<T> where T : IrNode
    {
        public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) => writer.WriteStringValue(value.GetType().Name);
    }
}
