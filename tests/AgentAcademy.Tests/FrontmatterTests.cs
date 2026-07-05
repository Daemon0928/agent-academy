using AgentAcademy.Infrastructure.Content;

namespace AgentAcademy.Tests;

public class FrontmatterTests
{
    [Fact]
    public void Parses_meta_and_body()
    {
        const string doc = """
            ---
            slug: p0-m1-l1
            title: "What is a token?"
            minutes: 12
            order: 1
            objectives:
              - "First objective"
              - "Second objective"
            ---

            # Heading

            Body text.
            """;

        var (meta, body) = Frontmatter.Parse<LessonFrontmatter>(doc);

        Assert.Equal("p0-m1-l1", meta.Slug);
        Assert.Equal("What is a token?", meta.Title);
        Assert.Equal(12, meta.Minutes);
        Assert.Equal(2, meta.Objectives.Count);
        Assert.StartsWith("# Heading", body);
        Assert.Contains("Body text.", body);
    }

    [Fact]
    public void Handles_crlf_line_endings()
    {
        var doc = "---\r\nslug: x\r\ntitle: T\r\nminutes: 5\r\norder: 1\r\n---\r\n\r\nBody.";
        var (meta, body) = Frontmatter.Parse<LessonFrontmatter>(doc);
        Assert.Equal("x", meta.Slug);
        Assert.Equal("Body.", body.Trim());
    }

    [Fact]
    public void Missing_opening_fence_throws()
    {
        Assert.Throws<FormatException>(() => Frontmatter.Parse<LessonFrontmatter>("no frontmatter here"));
    }

    [Fact]
    public void Missing_closing_fence_throws()
    {
        Assert.Throws<FormatException>(() => Frontmatter.Parse<LessonFrontmatter>("---\nslug: x\nno closing"));
    }
}
