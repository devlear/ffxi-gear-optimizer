using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace FFXIGearOptimizer.Core.Inventory;

public sealed record InvDumpRow(string ItemName, string ItemNameLog, int? Rank, string Augments, string Container = "");

public static partial class InvDumpFile
{
    public static IReadOnlyList<InvDumpRow> Parse(string csv)
    {
        var lines = ReadRecords(csv).GetEnumerator();
        if (!lines.MoveNext()) throw new FormatException("The file is empty.");

        var header = lines.Current;
        int Column(string name) => header.FindIndex(h => string.Equals(h.Trim(), name, StringComparison.OrdinalIgnoreCase));
        var nameCol = Column("item_name");
        if (nameCol < 0) throw new FormatException("This isn't an InvDump inventory file: it has no item_name column.");
        var logCol = Column("item_name_log");
        var rankCol = Column("rank");
        var augCol = Column("augments");
        var containerCol = Column("container_name");

        string At(List<string> fields, int col) => col >= 0 && col < fields.Count ? fields[col] : "";

        var rows = new List<InvDumpRow>();
        while (lines.MoveNext())
        {
            var fields = lines.Current;
            var name = At(fields, nameCol).Trim();
            if (name.Length == 0) continue;
            int? rank = int.TryParse(At(fields, rankCol), NumberStyles.Integer, CultureInfo.InvariantCulture, out var r) ? r : null;
            rows.Add(new InvDumpRow(name, At(fields, logCol).Trim(), rank, At(fields, augCol).Trim(), At(fields, containerCol).Trim()));
        }
        return rows;
    }

    public static bool IsEquipOnly(IReadOnlyList<InvDumpRow> rows) =>
        rows.Count > 0 && rows.All(r =>
            r.Container.Equals("inventory", StringComparison.OrdinalIgnoreCase)
            || r.Container.StartsWith("wardrobe", StringComparison.OrdinalIgnoreCase));

    public static string? CharacterFromFileName(string fileName)
    {
        var m = FileNamePattern().Match(Path.GetFileName(fileName));
        return m.Success ? m.Groups[1].Value : null;
    }

    private static IEnumerable<List<string>> ReadRecords(string text)
    {
        var fields = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                    else inQuotes = false;
                }
                else field.Append(c);
                continue;
            }
            switch (c)
            {
                case '"': inQuotes = true; break;
                case ',': fields.Add(field.ToString()); field.Clear(); break;
                case '\r': break;
                case '\n':
                    fields.Add(field.ToString()); field.Clear();
                    if (fields.Count > 1 || fields[0].Length > 0) yield return fields;
                    fields = new List<string>();
                    break;
                default: field.Append(c); break;
            }
        }
        fields.Add(field.ToString());
        if (fields.Count > 1 || fields[0].Length > 0) yield return fields;
    }

    [GeneratedRegex(@"^inventory_full_(.+)_\d{8}_\d{6}\.csv$", RegexOptions.IgnoreCase)]
    private static partial Regex FileNamePattern();
}
