using System.Text;
using System.Text.RegularExpressions;
using FFXIGearOptimizer.Core.GearSwap.Models;

namespace FFXIGearOptimizer.Core.GearSwap.Services;

public class GearSwapParser
{
    private static readonly Dictionary<string, string> SlotKeyMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["main"] = "main", ["sub"] = "sub",
        ["range"] = "ranged", ["ranged"] = "ranged", ["ammo"] = "ammo",
        ["head"] = "head", ["neck"] = "neck",
        ["ear1"] = "ear1", ["ear2"] = "ear2", ["left_ear"] = "ear1", ["right_ear"] = "ear2",
        ["body"] = "body", ["hands"] = "hands",
        ["ring1"] = "ring1", ["ring2"] = "ring2", ["left_ring"] = "ring1", ["right_ring"] = "ring2",
        ["back"] = "back", ["waist"] = "waist", ["legs"] = "legs", ["feet"] = "feet"
    };

    public GearSwapFile Parse(string filePath)
    {
        var content = File.ReadAllText(filePath);
        var result = ParseContent(content, Path.GetFileNameWithoutExtension(filePath));
        result.FilePath = filePath;
        return result;
    }

    public GearSwapFile ParseContent(string content, string fileName)
    {
        var parts = fileName.Split('_');

        return new GearSwapFile
        {
            FilePath = fileName,
            CharacterName = parts.Length >= 1 ? parts[0] : fileName,
            Job = parts.Length >= 2 ? parts[1] : string.Empty,
            Sets = ExtractSets(StripComments(content))
        };
    }

    private static readonly Regex VariablePattern = new(
        @"(?<![\w.\]])(?:local\s+)?([A-Za-z_]\w*(?:\.\w+)*)\s*=\s*(?=[""'{])", RegexOptions.Compiled);

    private static readonly Regex AssignPattern = new(@"(?<![\w.])sets(" + SetPath + @")\s*=(?!=)\s*", RegexOptions.Compiled);

    private static readonly Regex SetReferencePattern = new(@"\Gsets(" + SetPath + @")(?!\w)\s*(?![\s.\[(])", RegexOptions.Compiled);

    private static readonly Regex SetCombinePattern = new(@"\Gset_combine\s*(?=\()", RegexOptions.Compiled);

    private static readonly Regex PathSegmentPattern = new(@"\.(\w+)|\[\s*(?:""((?:[^""\\]|\\.)*)""|'((?:[^'\\]|\\.)*)')\s*\]", RegexOptions.Compiled);

    private static readonly Regex EntryPattern = new(
        @"^\s*(?:(\w+)|\[\s*[""'](\w+)[""']\s*\])\s*=\s*(.*?)\s*$", RegexOptions.Compiled | RegexOptions.Singleline);

    private static readonly Regex NamePattern = new(@"\bname\s*=\s*(?:""([^""]*)""|'([^']*)')", RegexOptions.Compiled);

    private static readonly Regex MirdainIncludePattern = new(
        @"\binclude\s*\(?\s*[""']Mirdain-Include(?:\.lua)?[""']", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private const string SetPath = @"(?:\.\w+|\[\s*(?:""(?:[^""\\]|\\.)*""|'(?:[^'\\]|\\.)*')\s*\])+";

    private sealed record ParseContext(
        string Content,
        Dictionary<string, GearSwapSlotItem> Variables,
        Dictionary<string, GearSwapSet> Resolved,
        HashSet<string> AssignedInFile,
        bool UsesMirdainInclude);

    private sealed record SetValue(Dictionary<string, GearSwapSlotItem?> Slots, bool IsPartial);

    private static Dictionary<string, GearSwapSlotItem> ExtractVariables(string content)
    {
        var result = new Dictionary<string, GearSwapSlotItem>(StringComparer.OrdinalIgnoreCase);
        foreach (Match m in VariablePattern.Matches(content))
        {
            var name = m.Groups[1].Value;
            if (SlotKeyMap.ContainsKey(name) || name.StartsWith("sets.", StringComparison.Ordinal)) continue;

            var valueStart = m.Index + m.Length;
            if (content[valueStart] == '{')
            {
                if (ExtractBalanced(content, valueStart) is { } table && ParseInlineItem(table) is { } item)
                    result[name] = item;
            }
            else if (ReadString(content, valueStart) is { Length: > 0 } text)
            {
                result.TryAdd(name, new GearSwapSlotItem { ItemName = text });
            }
        }
        return result;
    }

    private static List<GearSwapSet> ExtractSets(string content)
    {
        var assignments = AssignPattern.Matches(content);
        var context = new ParseContext(
            content,
            ExtractVariables(content),
            new Dictionary<string, GearSwapSet>(StringComparer.OrdinalIgnoreCase),
            assignments.Select(m => NormalizePath(m.Groups[1].Value)).ToHashSet(StringComparer.OrdinalIgnoreCase),
            MirdainIncludePattern.IsMatch(content));

        var order = new List<string>();
        foreach (Match m in assignments)
        {
            var key = NormalizePath(m.Groups[1].Value);
            var value = ParseSetValue(context, m.Index + m.Length, key);
            if (value == null) continue;

            if (!context.Resolved.TryGetValue(key, out var previous))
                order.Add(key);
            context.Resolved[key] = new GearSwapSet
            {
                Name = previous?.Name ?? "sets" + m.Groups[1].Value,
                Category = ExtractCategory(m.Groups[1].Value),
                Slots = value.Slots,
                IsPartial = value.IsPartial
            };
        }
        return order.Select(k => context.Resolved[k]).ToList();
    }

    /// <summary>The set written at <paramref name="start"/>: a table, another set or a set_combine. Null when it is none of these.</summary>
    private static SetValue? ParseSetValue(ParseContext context, int start, string assignedTo)
    {
        var content = context.Content;
        if (start >= content.Length) return null;

        if (content[start] == '{')
            return ExtractBalanced(content, start) is { } table ? ParseSlotTable(table, context.Variables) : null;

        var combine = SetCombinePattern.Match(content, start);
        if (combine.Success)
            return ParseSetCombine(context, start + combine.Length, assignedTo);

        var reference = SetReferencePattern.Match(content, start);
        if (reference.Success)
            return ResolveSet(context, NormalizePath(reference.Groups[1].Value), assignedTo);

        return content.AsSpan(start).StartsWith("sets") ? new SetValue(NewSlots(), true) : null;
    }

    private static SetValue ParseSetCombine(ParseContext context, int parenthesis, string assignedTo)
    {
        var slots = NewSlots();
        if (ExtractBalanced(context.Content, parenthesis) is not { } arguments)
            return new SetValue(slots, true);

        var isPartial = false;
        foreach (var (offset, text) in SplitTopLevel(arguments))
        {
            if (string.IsNullOrWhiteSpace(text)) continue;

            var start = parenthesis + offset + (text.Length - text.TrimStart().Length);
            var value = ParseSetValue(context, start, assignedTo);
            isPartial |= value?.IsPartial ?? true;
            foreach (var (slot, item) in value?.Slots ?? [])
                slots[slot] = item;
        }
        return new SetValue(slots, isPartial);
    }

    /// <summary>
    /// A set read earlier in the file. Mirdain-Include creates its base sets empty before the job file runs, so with that
    /// include a set the file has not assigned is empty rather than unknown.
    /// </summary>
    private static SetValue ResolveSet(ParseContext context, string key, string assignedTo)
    {
        if (context.Resolved.TryGetValue(key, out var set))
            return new SetValue(new(set.Slots, StringComparer.OrdinalIgnoreCase), set.IsPartial);

        var isIncludeSet = context.UsesMirdainInclude
            && (!context.AssignedInFile.Contains(key) || string.Equals(key, assignedTo, StringComparison.OrdinalIgnoreCase));
        return new SetValue(NewSlots(), !isIncludeSet);
    }

    private static SetValue ParseSlotTable(string table, Dictionary<string, GearSwapSlotItem> variables)
    {
        var slots = NewSlots();
        var isPartial = false;
        foreach (var (_, text) in SplitTopLevel(table))
        {
            var entry = EntryPattern.Match(text);
            if (!entry.Success) continue;

            var key = entry.Groups[1].Success ? entry.Groups[1].Value : entry.Groups[2].Value;
            if (!SlotKeyMap.TryGetValue(key, out var slot)) continue;

            var value = entry.Groups[3].Value;
            if (value.StartsWith('"') || value.StartsWith('\''))
                slots[slot] = ReadString(value, 0) is { Length: > 0 } name && name != "empty" ? new GearSwapSlotItem { ItemName = name } : null;
            else if (value.StartsWith('{'))
                slots[slot] = ParseInlineItem(value);
            else if (value == "empty")
                slots[slot] = null;
            else if (variables.TryGetValue(value, out var item))
                slots[slot] = new GearSwapSlotItem { ItemName = item.ItemName, Augments = [.. item.Augments] };
            else
                isPartial = true;
        }
        return new SetValue(slots, isPartial);
    }

    private static GearSwapSlotItem? ParseInlineItem(string table)
    {
        var name = NamePattern.Match(table);
        if (!name.Success) return null;

        var augments = new List<string>();
        var list = Regex.Match(table, @"\baugments\s*=\s*(?=\{)");
        if (list.Success && ExtractBalanced(table, list.Index + list.Length) is { } inner)
            foreach (var (_, text) in SplitTopLevel(inner))
                if (ReadString(text.Trim(), 0) is { Length: > 0 } augment)
                    augments.Add(augment);

        return new GearSwapSlotItem { ItemName = name.Groups[1].Success ? name.Groups[1].Value : name.Groups[2].Value, Augments = augments };
    }

    private static Dictionary<string, GearSwapSlotItem?> NewSlots() => new(StringComparer.OrdinalIgnoreCase);

    /// <summary>One key for a set path however it is written: .Name, ['Name'] and ["Name"] are the same set.</summary>
    private static string NormalizePath(string path) =>
        string.Join('\u001f', PathSegmentPattern.Matches(path).Select(m => m.Groups.Values.Skip(1).First(g => g.Success).Value.Replace("\\", "")));

    private static string StripComments(string content)
    {
        var result = new StringBuilder(content.Length);
        for (var i = 0; i < content.Length;)
        {
            if (content[i] is '"' or '\'')
            {
                var end = SkipString(content, i);
                result.Append(content, i, end - i);
                i = end;
            }
            else if (content[i] == '-' && i + 1 < content.Length && content[i + 1] == '-')
            {
                var block = Regex.Match(content.Substring(i, Math.Min(32, content.Length - i)), @"^--\[(=*)\[");
                var close = block.Success ? $"]{block.Groups[1].Value}]" : "\n";
                var end = content.IndexOf(close, i, StringComparison.Ordinal);
                result.Append(' ');
                i = end < 0 ? content.Length : block.Success ? end + close.Length : end;
            }
            else
            {
                result.Append(content[i++]);
            }
        }
        return result.ToString();
    }

    /// <summary>The index just past the string that opens at <paramref name="start"/>. An unclosed string ends with its line.</summary>
    private static int SkipString(string content, int start)
    {
        for (var i = start + 1; i < content.Length; i++)
        {
            if (content[i] == '\\') i++;
            else if (content[i] == content[start]) return i + 1;
            else if (content[i] == '\n') return i;
        }
        return content.Length;
    }

    private static string? ReadString(string content, int start)
    {
        if (start >= content.Length || content[start] is not ('"' or '\'')) return null;
        var end = SkipString(content, start);
        return end - start >= 2 && content[end - 1] == content[start]
            ? Regex.Replace(content.Substring(start + 1, end - start - 2), @"\\(.)", "$1")
            : null;
    }

    /// <summary>The text from the bracket at <paramref name="start"/> to the one that closes it.</summary>
    private static string? ExtractBalanced(string content, int start)
    {
        var depth = 0;
        for (var i = start; i < content.Length;)
        {
            var c = content[i];
            if (c is '"' or '\'')
            {
                i = SkipString(content, i);
                continue;
            }
            if (c is '{' or '(' or '[') depth++;
            else if (c is '}' or ')' or ']' && --depth == 0) return content.Substring(start, i - start + 1);
            i++;
        }
        return null;
    }

    /// <summary>The comma-separated parts inside a bracketed text, with where each starts in it.</summary>
    private static IEnumerable<(int Offset, string Text)> SplitTopLevel(string bracketed)
    {
        var depth = 0;
        var from = 1;
        for (var i = 1; i < bracketed.Length - 1;)
        {
            var c = bracketed[i];
            if (c is '"' or '\'')
            {
                i = Math.Min(SkipString(bracketed, i), bracketed.Length - 1);
                continue;
            }
            if (c is '{' or '(' or '[') depth++;
            else if (c is '}' or ')' or ']') depth--;
            else if (c is ',' or ';' && depth == 0)
            {
                yield return (from, bracketed.Substring(from, i - from));
                from = i + 1;
            }
            i++;
        }
        if (from < bracketed.Length - 1)
            yield return (from, bracketed.Substring(from, bracketed.Length - 1 - from));
    }

    private static string ExtractCategory(string setPath)
    {
        var trimmed = setPath.TrimStart('.');
        var sep = trimmed.IndexOfAny(['.', '[']);
        return sep > 0 ? trimmed.Substring(0, sep) : trimmed;
    }
}
