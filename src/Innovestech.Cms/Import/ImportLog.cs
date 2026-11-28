using System.Text;

namespace Innovestech.Cms.Import;

/// <summary>Collects a readable report of everything the import did, written to umbraco/Logs at the end.</summary>
public class ImportLog
{
    private readonly StringBuilder _text = new();

    public int Warnings { get; private set; }

    public void Section(string title) => _text.AppendLine().AppendLine($"== {title} ==");

    public void Info(string message) => _text.AppendLine("  " + message);

    public void Warn(string message)
    {
        Warnings++;
        _text.AppendLine("  WARNING: " + message);
    }

    public override string ToString() => _text.ToString();
}
