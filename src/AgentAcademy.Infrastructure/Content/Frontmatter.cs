using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace AgentAcademy.Infrastructure.Content;

public static class Frontmatter
{
    private static readonly IDeserializer Yaml = new DeserializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance)
        .IgnoreUnmatchedProperties()
        .Build();

    /// <summary>
    /// Splits a markdown document into its YAML frontmatter (between leading "---" fences)
    /// and the markdown body, deserializing the frontmatter into <typeparamref name="T"/>.
    /// </summary>
    public static (T Meta, string Body) Parse<T>(string text)
    {
        var normalized = text.Replace("\r\n", "\n");
        if (!normalized.StartsWith("---\n", StringComparison.Ordinal))
            throw new FormatException("Document does not start with a '---' frontmatter fence.");

        var end = normalized.IndexOf("\n---", 4, StringComparison.Ordinal);
        if (end < 0)
            throw new FormatException("Frontmatter closing '---' fence not found.");

        var yaml = normalized[4..end];
        var bodyStart = normalized.IndexOf('\n', end + 1);
        var body = bodyStart < 0 ? "" : normalized[(bodyStart + 1)..].TrimStart('\n');

        var meta = Yaml.Deserialize<T>(yaml)
            ?? throw new FormatException("Frontmatter deserialized to null.");
        return (meta, body);
    }
}
