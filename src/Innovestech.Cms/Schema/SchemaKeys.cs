using System.Security.Cryptography;
using System.Text;

namespace Innovestech.Cms.Schema;

/// <summary>
/// Deterministic keys so every environment (dev, live) gets identical data type and content type GUIDs.
/// This keeps uSync exports, the content importer and Delivery API references stable.
/// Content and media keep their original Umbraco 8 keys (set by the importer), not these.
/// </summary>
public static class SchemaKeys
{
    public static Guid For(string kind, string name)
    {
        var hash = MD5.HashData(Encoding.UTF8.GetBytes($"innovestech:{kind}:{name}"));
        hash[6] = (byte)((hash[6] & 0x0F) | 0x30); // version 3 style
        hash[8] = (byte)((hash[8] & 0x3F) | 0x80);
        return new Guid(hash);
    }

    public static Guid DataType(string name) => For("datatype", name);
    public static Guid ContentType(string alias) => For("contenttype", alias);
}
