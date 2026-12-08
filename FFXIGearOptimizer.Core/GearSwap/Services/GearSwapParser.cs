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

        var gearVars = ExtractGearVariables(content);
        var sets = ExtractSets(content, gearVars);

        return new GearSwapFile
        {
            FilePath = fileName,
            CharacterName = parts.Length >= 1 ? parts[0] : fileName,
            Job = parts.Length >= 2 ? parts[1] : string.Empty,
            Sets = sets
        };
    }

    private static Dictionary<string, GearSwapSlotItem> ExtractGearVariables(string content)
    {
        var result = new Dictionary<string, GearSwapSlotItem>(StringComparer.OrdinalIgnoreCase);
        var pattern = new Regex(@"gear\.(\w+)\s*=\s*\{");
        foreach (Match m in pattern.Matches(content))
        {
            var braceStart = m.Index + m.Length - 1;
            var tableStr = ExtractBalancedBraces(content, braceStart);
            if (tableStr == null) continue;
            var item = ParseInlineItem(tableStr);
            if (item != null) result[m.Groups[1].Value] = item;
        }
        return result;
    }

    private static Dictionary<string, string> ExtractStringVariables(string content)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var pattern = new Regex(@"(?:local\s+)?(\w+)\s*=\s*[""']([^""']+)[""']");
        foreach (Match m in pattern.Matches(content))
        {
            var key = m.Groups[1].Value;
            if (!SlotKeyMap.ContainsKey(key))
                result.TryAdd(key, m.Groups[2].Value);
        }
        return result;
    }

    private static List<GearSwapSet> ExtractSets(string content, Dictionary<string, GearSwapSlotItem> gearVars)
    {
        var result = new List<GearSwapSet>();
        var resolved = new Dictionary<string, GearSwapSet>(StringComparer.OrdinalIgnoreCase);
        var stringVars = ExtractStringVariables(content);

        var assignPattern = new Regex(
            @"sets((?:\.\w+|\[['""]\s*[^'""]*\s*['""]\])+)\s*=\s*",
            RegexOptions.Multiline);

        foreach (Match m in assignPattern.Matches(content))
        {
            var setPath = m.Groups[1].Value;
            var setName = "sets" + setPath;
            var category = ExtractCategory(setPath);
            var vi = m.Index + m.Length;

            while (vi < content.Length && content[vi] is ' ' or '\t') vi++;
            if (vi >= content.Length) continue;

            GearSwapSet? set = null;
            var rest = content.Substring(vi);

            if (content[vi] == '{')
            {
                var tableStr = ExtractBalancedBraces(content, vi);
                if (tableStr != null)
                    set = new GearSwapSet { Name = setName, Category = category, Slots = ParseSlotTable(tableStr, gearVars, stringVars) };
            }
            else if (rest.StartsWith("set_combine("))
            {
                set = ParseSetCombine(content, vi, setName, category, resolved, gearVars, stringVars);
            }
            else if (rest.StartsWith("sets.") || rest.StartsWith("sets["))
            {
                var aliasMatch = Regex.Match(rest, @"^(sets(?:\.\w+|\[['""]\s*[^'""]*\s*['""]\])+)");
                if (aliasMatch.Success)
                {
                    var aliasName = aliasMatch.Groups[1].Value;
                    if (resolved.TryGetValue(aliasName, out var src))
                        set = new GearSwapSet { Name = setName, Category = category, Slots = new(src.Slots), IsPartial = src.IsPartial };
                    else
                        set = new GearSwapSet { Name = setName, Category = category, IsPartial = true };
                }
            }

            if (set == null) continue;
            resolved[setName] = set;
            var existingIdx = result.FindIndex(s => s.Name == setName);
            if (existingIdx >= 0)
                result[existingIdx] = set;
            else
                result.Add(set);
        }
        return result;
    }

    private static GearSwapSet ParseSetCombine(
        string content, int vi, string setName, string category,
        Dictionary<string, GearSwapSet> resolved,
        Dictionary<string, GearSwapSlotItem> gearVars,
        Dictionary<string, string> stringVars)
    {
        var rest = content.Substring(vi);
        var m = Regex.Match(rest, @"^set_combine\s*\(\s*(sets(?:\.\w+|\[['""]\s*[^'""]*\s*['""]\])+)\s*,\s*\{");
        if (!m.Success)
            return new GearSwapSet { Name = setName, Category = category, IsPartial = true };

        var baseName = m.Groups[1].Value;
        var overrideBraceIndex = vi + m.Length - 1;
        var overrideStr = ExtractBalancedBraces(content, overrideBraceIndex);
        var overrides = overrideStr != null ? ParseSlotTable(overrideStr, gearVars, stringVars) : new();

        bool isPartial = false;
        var slots = new Dictionary<string, GearSwapSlotItem?>(StringComparer.OrdinalIgnoreCase);

        if (resolved.TryGetValue(baseName, out var baseSet))
        {
            foreach (var (k, v) in baseSet.Slots) slots[k] = v;
            if (baseSet.IsPartial) isPartial = true;
        }
        else
        {
            isPartial = true;
        }

        foreach (var (k, v) in overrides) slots[k] = v;
        return new GearSwapSet { Name = setName, Category = category, Slots = slots, IsPartial = isPartial };
    }

    private static Dictionary<string, GearSwapSlotItem?> ParseSlotTable(
        string tableStr, Dictionary<string, GearSwapSlotItem> gearVars, Dictionary<string, string> stringVars)
    {
        var slots = new Dictionary<string, GearSwapSlotItem?>(StringComparer.OrdinalIgnoreCase);
        var inner = tableStr.Length > 2 ? tableStr.Substring(1, tableStr.Length - 2) : string.Empty;

        foreach (var (luaKey, appKey) in SlotKeyMap)
        {
            var m = Regex.Match(inner, $@"\b{Regex.Escape(luaKey)}\s*=\s*");
            if (!m.Success) continue;

            var rest = inner.Substring(m.Index + m.Length);

            if (rest.StartsWith("\"") || rest.StartsWith("'"))
            {
                var q = rest[0];
                var end = rest.IndexOf(q, 1);
                if (end > 0) slots[appKey] = new GearSwapSlotItem { ItemName = rest.Substring(1, end - 1) };
            }
            else if (rest.StartsWith("{"))
            {
                var sub = ExtractBalancedBraces(rest, 0);
                if (sub != null) slots[appKey] = ParseInlineItem(sub);
            }
            else if (rest.StartsWith("gear."))
            {
                var vm = Regex.Match(rest, @"^gear\.(\w+)");
                if (vm.Success && gearVars.TryGetValue(vm.Groups[1].Value, out var gi))
                    slots[appKey] = new GearSwapSlotItem { ItemName = gi.ItemName, Augments = new List<string>(gi.Augments) };
            }
            else if (rest.StartsWith("empty"))
            {
                slots[appKey] = null;
            }
            else
            {
                var vm = Regex.Match(rest, @"^(\w+)");
                if (vm.Success && stringVars.TryGetValue(vm.Groups[1].Value, out var aliasName))
                    slots[appKey] = new GearSwapSlotItem { ItemName = aliasName };
            }
        }
        return slots;
    }

    private static GearSwapSlotItem? ParseInlineItem(string tableStr)
    {
        var nameMatch = Regex.Match(tableStr, @"name\s*=\s*""([^""]*)""");
        if (!nameMatch.Success) return null;

        var augments = new List<string>();
        var augMatch = Regex.Match(tableStr, @"augments\s*=\s*\{([^}]*)\}");
        if (augMatch.Success)
            foreach (Match aug in Regex.Matches(augMatch.Groups[1].Value, @"['""](.*?)['""]"))
                augments.Add(aug.Groups[1].Value);

        return new GearSwapSlotItem { ItemName = nameMatch.Groups[1].Value, Augments = augments };
    }

    private static string? ExtractBalancedBraces(string content, int start)
    {
        if (start < 0 || start >= content.Length || content[start] != '{') return null;
        int depth = 0;
        bool inStr = false;
        char strChar = '"';

        for (int i = start; i < content.Length; i++)
        {
            char c = content[i];
            if (inStr)
            {
                if (c == '\\') { i++; }  // skip escaped character
                else if (c == strChar) { inStr = false; }
            }
            else if (c == '"' || c == '\'') { inStr = true; strChar = c; }
            else if (c == '{') depth++;
            else if (c == '}') { if (--depth == 0) return content.Substring(start, i - start + 1); }
        }
        return null;
    }

    private static string ExtractCategory(string setPath)
    {
        var trimmed = setPath.TrimStart('.');
        var sep = trimmed.IndexOfAny(['.', '[']);
        return sep > 0 ? trimmed.Substring(0, sep) : trimmed;
    }
}
