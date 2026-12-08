using System.Buffers;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using FFXIGearOptimizer.Core.Models;

namespace FFXIGearOptimizer.Core.Mechanics.Services.HillClimb;

/// <summary>
/// The JSON messages between the page and a hill-climb worker. Full <see cref="GearItem"/> JSON (the model's own attributes,
/// extension data included) crosses once per run, in the start message, so a worker evaluates exactly the items the page has.
/// <list type="bullet">
/// <item>Start: <c>{ runId, context, candidates: { slot: [item | null] } }</c>, the run's <see cref="HillClimbRunContext"/>
/// with its candidate lists sent separately (so they can be written in pieces).</item>
/// <item>Candidates: <c>{ runId, bestSet: { slot: ref }, slot, items: [ref] }</c>.</item>
/// <item>Pairs: <c>{ runId, bestSet: { slot: ref }, slot1, slot2, pairs: [[refA, refB]] }</c>.</item>
/// <item>Result: <c>{ runId, fitness: [number | null] }</c>, or <c>{ runId, error }</c> when the worker could not evaluate the batch.</item>
/// </list>
/// A <c>ref</c> is an item in a batch: <c>null</c> for an empty slot, the item's index in the run's candidate list for the
/// slot it is placed in (see <see cref="HillClimbItemIndex"/>), or the item's full JSON when it is not in that list.
/// </summary>
public static class HillClimbWire
{
    /// <summary>The one options instance both sides use: default (exact-case) names and NaN/Infinity allowed in numbers.</summary>
    public static JsonSerializerOptions Options { get; } = new()
    {
        NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<GearItem?>> NoCandidates =
        new Dictionary<string, IReadOnlyList<GearItem?>>();

    public static string SerializeStart(Guid runId, HillClimbRunContext ctx)
    {
        var writing = SerializeStartAsync(runId, ctx, pauseAsync: null, TimeSpan.MaxValue);
        // No pause, so nothing awaits: the task has already completed.
        Debug.Assert(writing.IsCompleted);
        return writing.GetAwaiter().GetResult();
    }

    /// <summary>
    /// The start message, written in pieces: after each <paramref name="slice"/> of writing time, it awaits
    /// <paramref name="pauseAsync"/> (between items), so a large run does not block the page in one long task.
    /// </summary>
    public static async Task<string> SerializeStartAsync(Guid runId, HillClimbRunContext ctx, Func<Task>? pauseAsync, TimeSpan slice) =>
        Encoding.UTF8.GetString(await SerializeStartUtf8Async(runId, ctx, pauseAsync, slice));

    /// <summary>
    /// <see cref="SerializeStartAsync"/> as UTF-8 bytes. The browser hands these to JavaScript as a byte array, which is
    /// far cheaper there than a multi-megabyte .NET string (decoded, then JSON-escaped for interop).
    /// </summary>
    public static async Task<byte[]> SerializeStartUtf8Async(Guid runId, HillClimbRunContext ctx, Func<Task>? pauseAsync, TimeSpan slice)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using var w = new Utf8JsonWriter(buffer);
        w.WriteStartObject();
        w.WriteString("runId", runId);
        w.WritePropertyName("context");
        JsonSerializer.Serialize(w, ctx with { Candidates = NoCandidates }, Options);
        w.WritePropertyName("candidates");
        w.WriteStartObject();
        long since = Stopwatch.GetTimestamp();
        foreach (var (slot, list) in ctx.Candidates)
        {
            w.WritePropertyName(slot);
            w.WriteStartArray();
            foreach (var item in list)
            {
                if (pauseAsync != null && Stopwatch.GetElapsedTime(since) >= slice)
                {
                    await pauseAsync();
                    since = Stopwatch.GetTimestamp();
                }
                if (item == null) w.WriteNullValue();
                else JsonSerializer.Serialize(w, item, Options);
            }
            w.WriteEndArray();
        }
        w.WriteEndObject();
        w.WriteEndObject();
        w.Flush();
        return buffer.WrittenSpan.ToArray();
    }

    /// <summary>
    /// A candidates batch whose shared part (run id, <paramref name="bestSet"/>, slot) is written once; each chunk then adds
    /// only its own item references (<see cref="BatchMessage.Serialize(Range)"/>).
    /// </summary>
    public static BatchMessage PrepareCandidates(Guid runId, HillClimbItemIndex index, IReadOnlyDictionary<string, GearItem?> bestSet,
        string slot, IReadOnlyList<GearItem?> items) =>
        new(Head(runId, index, bestSet, w => w.WriteString("slot", slot), "items"), items.Count,
            (w, i) => WriteRef(w, index, slot, items[i]));

    /// <summary>A pairs batch: <paramref name="pairs"/>' A items are placed in <paramref name="slot1"/>, their B items in <paramref name="slot2"/>.</summary>
    public static BatchMessage PreparePairs(Guid runId, HillClimbItemIndex index, IReadOnlyDictionary<string, GearItem?> bestSet,
        string slot1, string slot2, IReadOnlyList<(GearItem? A, GearItem? B)> pairs) =>
        new(Head(runId, index, bestSet, w => { w.WriteString("slot1", slot1); w.WriteString("slot2", slot2); }, "pairs"), pairs.Count,
            (w, i) =>
            {
                w.WriteStartArray();
                WriteRef(w, index, slot1, pairs[i].A);
                WriteRef(w, index, slot2, pairs[i].B);
                w.WriteEndArray();
            });

    /// <summary>A whole candidates batch as one message.</summary>
    public static string SerializeCandidates(Guid runId, HillClimbItemIndex index, IReadOnlyDictionary<string, GearItem?> bestSet,
        string slot, IReadOnlyList<GearItem?> items) =>
        PrepareCandidates(runId, index, bestSet, slot, items).Serialize(..);

    /// <summary>A whole pairs batch as one message.</summary>
    public static string SerializePairs(Guid runId, HillClimbItemIndex index, IReadOnlyDictionary<string, GearItem?> bestSet,
        string slot1, string slot2, IReadOnlyList<(GearItem? A, GearItem? B)> pairs) =>
        PreparePairs(runId, index, bestSet, slot1, slot2, pairs).Serialize(..);

    /// <summary>A worker's result, in the batch's order. Throws <see cref="InvalidOperationException"/> when it is an error result.</summary>
    public static (Guid RunId, double?[] Fitness) DeserializeResult(string json)
    {
        var result = JsonSerializer.Deserialize<ResultMessage>(json, Options)
            ?? throw new InvalidOperationException("Hill-climb worker returned an empty result.");
        if (result.Error != null)
            throw new InvalidOperationException($"Hill-climb worker failed for run {result.RunId}: {result.Error}");
        return (result.RunId, result.Fitness ?? throw new InvalidOperationException("Hill-climb worker result has no fitness list."));
    }

    /// <summary>One batch's shared part and how to write each of its elements.</summary>
    public sealed class BatchMessage
    {
        private readonly string _head;
        private readonly Action<Utf8JsonWriter, int> _writeElement;

        internal BatchMessage(string head, int count, Action<Utf8JsonWriter, int> writeElement)
        {
            _head = head;
            Count = count;
            _writeElement = writeElement;
        }

        /// <summary>The number of items (or pairs) in the whole batch.</summary>
        public int Count { get; }

        /// <summary>The message for the batch's elements in <paramref name="range"/>.</summary>
        public string Serialize(Range range)
        {
            var (offset, length) = range.GetOffsetAndLength(Count);
            var buffer = new ArrayBufferWriter<byte>();
            using (var w = new Utf8JsonWriter(buffer))
            {
                w.WriteStartArray();
                for (int i = offset; i < offset + length; i++) _writeElement(w, i);
                w.WriteEndArray();
            }
            return string.Concat(_head, Encoding.UTF8.GetString(buffer.WrittenSpan), "}");
        }
    }

    /// <summary><c>{"runId":…,"bestSet":{…},&lt;slots&gt;,"&lt;listName&gt;":</c> — an open object awaiting its list.</summary>
    private static string Head(Guid runId, HillClimbItemIndex index, IReadOnlyDictionary<string, GearItem?> bestSet,
        Action<Utf8JsonWriter> writeSlots, string listName)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var w = new Utf8JsonWriter(buffer))
        {
            w.WriteStartObject();
            w.WriteString("runId", runId);
            w.WritePropertyName("bestSet");
            w.WriteStartObject();
            foreach (var (slot, item) in bestSet)
            {
                w.WritePropertyName(slot);
                WriteRef(w, index, slot, item);
            }
            w.WriteEndObject();
            writeSlots(w);
            w.WritePropertyName(listName);
        }
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static void WriteRef(Utf8JsonWriter w, HillClimbItemIndex index, string slot, GearItem? item)
    {
        if (item == null) w.WriteNullValue();
        else if (index.TryGetIndex(slot, item, out int i)) w.WriteNumberValue(i);
        else JsonSerializer.Serialize(w, item, Options);
    }

    // ---- Worker side ----

    internal static StartMessage DeserializeStart(string json) =>
        JsonSerializer.Deserialize<StartMessage>(json, Options) ?? throw new InvalidOperationException("Empty start message.");

    /// <summary>The run's context with its candidate lists in place.</summary>
    internal static HillClimbRunContext ContextOf(StartMessage start) =>
        start.Candidates == null ? start.Context : start.Context with { Candidates = start.Candidates };

    internal static CandidatesMessage DeserializeCandidates(string json) =>
        JsonSerializer.Deserialize<CandidatesMessage>(json, Options) ?? throw new InvalidOperationException("Empty candidates message.");

    internal static PairsMessage DeserializePairs(string json) =>
        JsonSerializer.Deserialize<PairsMessage>(json, Options) ?? throw new InvalidOperationException("Empty pairs message.");

    /// <summary>
    /// A candidates message with its references resolved against <paramref name="candidates"/> (the run's lists).
    /// Throws when a reference is malformed or an index is out of range.
    /// </summary>
    internal static Candidates Decode(CandidatesMessage m, IReadOnlyDictionary<string, IReadOnlyList<GearItem?>> candidates) =>
        new(m.RunId, DecodeSet(m.BestSet, candidates), m.Slot, m.Items.Select(e => Resolve(e, m.Slot, candidates)).ToArray());

    internal static Pairs Decode(PairsMessage m, IReadOnlyDictionary<string, IReadOnlyList<GearItem?>> candidates) =>
        new(m.RunId, DecodeSet(m.BestSet, candidates), m.Slot1, m.Slot2, m.Pairs.Select(p =>
        {
            if (p is not { Length: 2 }) throw new JsonException("A pair must be a two-element array.");
            return (Resolve(p[0], m.Slot1, candidates), Resolve(p[1], m.Slot2, candidates));
        }).ToArray());

    /// <summary>Decodes a candidates message with no run lists, so every reference must be null or full JSON (tests).</summary>
    internal static Candidates DecodeCandidates(string json) => Decode(DeserializeCandidates(json), NoCandidates);

    private static Dictionary<string, GearItem?> DecodeSet(IReadOnlyDictionary<string, JsonElement> set,
        IReadOnlyDictionary<string, IReadOnlyList<GearItem?>> candidates) =>
        set.ToDictionary(kv => kv.Key, kv => Resolve(kv.Value, kv.Key, candidates));

    private static GearItem? Resolve(JsonElement reference, string slot, IReadOnlyDictionary<string, IReadOnlyList<GearItem?>> candidates)
    {
        switch (reference.ValueKind)
        {
            case JsonValueKind.Null or JsonValueKind.Undefined:
                return null;
            case JsonValueKind.Number:
                if (!reference.TryGetInt32(out int i))
                    throw new JsonException($"Item reference {reference.GetRawText()} in slot {slot} is not an index.");
                if (!candidates.TryGetValue(slot, out var list))
                    throw new InvalidOperationException($"Item index {i} for slot {slot}, which has no candidate list in this run.");
                if (i < 0 || i >= list.Count)
                    throw new InvalidOperationException($"Item index {i} is out of range for slot {slot} ({list.Count} candidates).");
                return list[i];
            case JsonValueKind.Object:
                return reference.Deserialize<GearItem>(Options);
            default:
                throw new JsonException($"Item reference in slot {slot} is a {reference.ValueKind}, not null, an index or an item.");
        }
    }

    internal static string SerializeResult(Guid runId, double?[] fitness) =>
        JsonSerializer.Serialize(new ResultMessage(runId, fitness, null), Options);

    internal static string SerializeError(Guid runId, string error) =>
        JsonSerializer.Serialize(new ResultMessage(runId, null, error), Options);

    internal sealed record StartMessage(
        [property: JsonPropertyName("runId")] Guid RunId,
        [property: JsonPropertyName("context")] HillClimbRunContext Context,
        [property: JsonPropertyName("candidates")] IReadOnlyDictionary<string, IReadOnlyList<GearItem?>>? Candidates);

    internal sealed record CandidatesMessage(
        [property: JsonPropertyName("runId")] Guid RunId,
        [property: JsonPropertyName("bestSet")] IReadOnlyDictionary<string, JsonElement> BestSet,
        [property: JsonPropertyName("slot")] string Slot,
        [property: JsonPropertyName("items")] IReadOnlyList<JsonElement> Items);

    internal sealed record PairsMessage(
        [property: JsonPropertyName("runId")] Guid RunId,
        [property: JsonPropertyName("bestSet")] IReadOnlyDictionary<string, JsonElement> BestSet,
        [property: JsonPropertyName("slot1")] string Slot1,
        [property: JsonPropertyName("slot2")] string Slot2,
        [property: JsonPropertyName("pairs")] IReadOnlyList<JsonElement[]?> Pairs);

    /// <summary>A decoded candidates batch.</summary>
    internal sealed record Candidates(Guid RunId, Dictionary<string, GearItem?> BestSet, string Slot, GearItem?[] Items);

    /// <summary>A decoded pairs batch.</summary>
    internal sealed record Pairs(Guid RunId, Dictionary<string, GearItem?> BestSet, string Slot1, string Slot2, (GearItem? A, GearItem? B)[] Items);

    internal sealed record ResultMessage(
        [property: JsonPropertyName("runId")] Guid RunId,
        [property: JsonPropertyName("fitness"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] double?[]? Fitness,
        [property: JsonPropertyName("error"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Error);
}
