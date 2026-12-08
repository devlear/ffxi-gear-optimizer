using System.Xml;
using System.Xml.Linq;

namespace FFXIGearOptimizer.Core.Gear.Import;

/// <summary>One item from a client data export (<c>*DatExport.xml</c>).</summary>
public sealed record ExportItem(string Name, string LogNameSingular, string Description, string SourceFile)
{
    /// <summary>The item's equip-slot bit mask as hex (the export's <c>slots</c> field, e.g. "0020" for body), or null.</summary>
    public string? Slots { get; init; }

    /// <summary>The item id (the export's <c>id</c> field), which the gear data stores as <c>IconId</c>.</summary>
    public string? Id { get; init; }

    /// <summary>The equip level (<c>level</c>), e.g. "99".</summary>
    public string? Level { get; init; }

    /// <summary>The item level (<c>iLevel</c>), "0" for items without one.</summary>
    public string? ILevel { get; init; }

    /// <summary>The job bit mask as hex (<c>jobs</c>); bit 1 is WAR.</summary>
    public string? Jobs { get; init; }

    /// <summary>The item flag bits as hex (<c>flags</c>); 0x8000 is Rare.</summary>
    public string? Flags { get; init; }

    /// <summary>Weapon damage (<c>damage</c>); weapon exports only.</summary>
    public string? Damage { get; init; }

    /// <summary>Weapon delay (<c>delay</c>); weapon exports only.</summary>
    public string? Delay { get; init; }

    /// <summary>The weapon skill id as hex (<c>skill</c>); weapon exports only.</summary>
    public string? Skill { get; init; }
}

/// <summary>
/// Streams the <c>&lt;thing&gt;</c> / <c>&lt;field name="..."&gt;</c> export format read by
/// <c>import-xml-gear.ps1</c>. Items the script skips as invalid (name or log name missing or ".",
/// or names starting with "Hexed ") are not returned.
/// </summary>
public static class ExportItemReader
{
    public static IEnumerable<ExportItem> Read(string xmlPath)
    {
        var sourceFile = Path.GetFileName(xmlPath);
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, IgnoreWhitespace = false };

        using var reader = XmlReader.Create(xmlPath, settings);
        reader.MoveToContent();
        if (reader.IsEmptyElement)
            yield break;
        reader.Read();

        while (!reader.EOF && reader.NodeType != XmlNodeType.EndElement)
        {
            if (reader.NodeType != XmlNodeType.Element)
            {
                reader.Read();
                continue;
            }

            var thing = (XElement)XNode.ReadFrom(reader);
            var name = Field(thing, "name");
            var logName = Field(thing, "log-name-singular");

            if (string.IsNullOrWhiteSpace(name) || name == "." || string.IsNullOrWhiteSpace(logName) || logName == ".")
                continue;
            if (name.StartsWith("Hexed ", StringComparison.OrdinalIgnoreCase))
                continue;

            yield return new ExportItem(name, logName, Field(thing, "description") ?? "", sourceFile)
            {
                Slots = Field(thing, "slots"),
                Id = Field(thing, "id"),
                Level = Field(thing, "level"),
                ILevel = Field(thing, "iLevel"),
                Jobs = Field(thing, "jobs"),
                Flags = Field(thing, "flags"),
                Damage = Field(thing, "damage"),
                Delay = Field(thing, "delay"),
                Skill = Field(thing, "skill"),
            };
        }
    }

    // Only direct children: the nested icon <thing> has its own name/id fields.
    private static string? Field(XElement thing, string fieldName) =>
        thing.Elements("field").FirstOrDefault(f => (string?)f.Attribute("name") == fieldName)?.Value;
}
