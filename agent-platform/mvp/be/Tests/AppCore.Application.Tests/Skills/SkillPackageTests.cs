using AppCore.Application.Features.Skills;
using System.IO.Compression;
using System.Text;

namespace AppCore.Application.Tests.Skills;

public sealed class SkillPackageTests
{
    private const string Md = "---\nname: bao-cao-tuan\ndescription: Lập báo cáo tuần kinh doanh. Dùng khi người dùng xin báo cáo tuần.\n---\n# Báo cáo tuần\n\nLàm cho {{company_name}}.\n";

    private static Dictionary<string, string> Files(params (string Path, string Content)[] extra)
    {
        var files = new Dictionary<string, string> { ["SKILL.md"] = Md };
        foreach (var (path, content) in extra)
            files[path] = content;
        return files;
    }

    private static MemoryStream Zip(params (string Name, byte[] Bytes)[] entries)
    {
        var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (name, bytes) in entries)
            {
                using var s = zip.CreateEntry(name).Open();
                s.Write(bytes);
            }
        ms.Position = 0;
        return ms;
    }

    private static byte[] Utf8(string s) => Encoding.UTF8.GetBytes(s);

    [Fact]
    public void Valid_package_is_parsed()
    {
        var result = SkillPackage.FromFiles(Files(("references/mau.md", "mẫu"), ("parameters.json",
            """[{"key":"company_name","label":"Tên công ty","default":"CN MED","required":true}]""")));

        Assert.True(result.Success, string.Join("; ", result.Errors));
        var skill = result.Skill!;
        Assert.Equal("bao-cao-tuan", skill.Code);
        Assert.Equal("Báo cáo tuần", skill.Name);
        Assert.StartsWith("Lập báo cáo tuần", skill.Description);
        Assert.Equal(["parameters.json", "references/mau.md"], skill.Files.Keys.Order());
        var p = Assert.Single(skill.Parameters);
        Assert.Equal(("company_name", "CN MED", true), (p.Key, p.Default, p.Required));
        Assert.Equal(64, skill.Checksum.Length);
        Assert.Empty(skill.Warnings);
    }

    [Fact]
    public void Checksum_changes_with_content_and_not_with_file_order()
    {
        var a = SkillPackage.ChecksumOf(new Dictionary<string, string> { ["a"] = "1", ["b"] = "2" });
        var reordered = SkillPackage.ChecksumOf(new Dictionary<string, string> { ["b"] = "2", ["a"] = "1" });
        var changed = SkillPackage.ChecksumOf(new Dictionary<string, string> { ["a"] = "1", ["b"] = "3" });

        Assert.Equal(a, reordered);
        Assert.NotEqual(a, changed);
    }

    [Fact]
    public void Undeclared_placeholder_is_a_warning_not_an_error()
    {
        var result = SkillPackage.FromFiles(Files());

        Assert.True(result.Success);
        Assert.Contains(result.Skill!.Warnings, w => w.Contains("company_name"));
    }

    [Theory]
    [InlineData("# không có frontmatter", "frontmatter")]
    [InlineData("---\nname: x\ndescription: d\n# thiếu dòng đóng", "đóng")]
    [InlineData("---\ndescription: thiếu name\n---\n", "name")]
    [InlineData("---\nname: Tên Có Dấu\ndescription: d\n---\n", "name")]
    [InlineData("---\nname: ok\n---\n", "description")]
    public void Bad_frontmatter_is_rejected(string md, string mentions)
    {
        var result = SkillPackage.FromFiles(new Dictionary<string, string> { ["SKILL.md"] = md });

        Assert.False(result.Success);
        Assert.Contains(result.Errors, e => e.Contains(mentions));
    }

    [Fact]
    public void Folded_and_quoted_frontmatter_values_are_read()
    {
        var folded = SkillPackage.ParseFrontmatter("---\nname: a\ndescription: >\n  dòng một\n  dòng hai\n---\nx");
        var quoted = SkillPackage.ParseFrontmatter("---\nname: \"a\"\ndescription: 'có: dấu hai chấm'\n---\nx");

        Assert.Equal("dòng một dòng hai", folded.Description);
        Assert.Equal(("a", "có: dấu hai chấm"), (quoted.Name, quoted.Description));
    }

    [Fact]
    public void Description_over_limit_is_rejected()
    {
        var md = $"---\nname: a\ndescription: {new string('x', SkillPackage.MaxDescriptionLength + 1)}\n---\n";

        Assert.Contains("tối đa", SkillPackage.ParseFrontmatter(md).Error);
    }

    [Theory]
    [InlineData("../evil.md")]
    [InlineData("a/../../evil.md")]
    [InlineData("/etc/passwd.md")]
    [InlineData("C:/windows/x.md")]
    [InlineData("a//b.md")]
    [InlineData("./a.md")]
    [InlineData("")]
    public void Unsafe_paths_are_rejected(string path)
    {
        Assert.False(SkillPackage.IsSafePath(path, out _));
        Assert.False(SkillPackage.FromFiles(Files((path, "x"))).Success);
    }

    [Fact]
    public void Backslashes_are_normalized()
    {
        Assert.True(SkillPackage.IsSafePath(@"references\a.md", out var normalized));
        Assert.Equal("references/a.md", normalized);
    }

    [Theory]
    [InlineData("run.exe")]
    [InlineData("image.png")]
    [InlineData("archive.zip")]
    [InlineData("noext")]
    public void Non_text_extensions_are_rejected(string path)
        => Assert.Contains(SkillPackage.FromFiles(Files((path, "x"))).Errors, e => e.Contains("văn bản"));

    [Fact]
    public void Nul_bytes_are_rejected()
        => Assert.False(SkillPackage.FromFiles(Files(("a.md", "x\0y"))).Success);

    [Fact]
    public void Missing_skill_md_is_rejected()
        => Assert.Contains("SKILL.md", SkillPackage.FromFiles(new Dictionary<string, string> { ["a.md"] = "x" }).Errors.Single());

    [Fact]
    public void Too_many_or_too_large_files_are_rejected()
    {
        var many = Enumerable.Range(0, SkillPackage.MaxFiles).Select(i => ($"r/{i}.md", "x")).ToArray();
        Assert.Contains(SkillPackage.FromFiles(Files(many)).Errors, e => e.Contains("quá"));

        var big = new string('x', SkillPackage.MaxFileBytes + 1);
        Assert.Contains(SkillPackage.FromFiles(Files(("big.md", big))).Errors, e => e.Contains("lớn hơn"));
    }

    [Theory]
    [InlineData("-----BEGIN RSA PRIVATE KEY-----\nabc")]
    [InlineData("khoá AKIAIOSFODNN7EXAMPLE")]
    [InlineData("sk-ant-api03-abcdefghijklmnopqrstuvwxyz")]
    [InlineData("ghp_abcdefghijklmnopqrstuvwxyz0123456789")]
    [InlineData("password = hunter2hunter2hunter2")]
    [InlineData("eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjM0NTY3ODkwIn0.abcdefghijklmnop")]
    public void Secrets_are_rejected(string content)
    {
        var result = SkillPackage.FromFiles(Files(("references/x.md", content)));

        Assert.False(result.Success);
        Assert.Contains(result.Errors, e => e.Contains("bí mật"));
    }

    [Fact]
    public void Normal_text_mentioning_passwords_is_not_flagged()
        => Assert.True(SkillPackage.FromFiles(Files(("r.md", "Đừng chia sẻ password hay api key với ai."))).Success);

    [Theory]
    [InlineData("""{"not":"array"}""")]
    [InlineData("""[{"key":"Bad Key"}]""")]
    [InlineData("""[{"key":"a"},{"key":"a"}]""")]
    [InlineData("""[{"key":"a","type":"file"}]""")]
    [InlineData("not json")]
    public void Bad_parameters_json_is_rejected(string json)
        => Assert.False(SkillPackage.FromFiles(Files(("parameters.json", json))).Success);

    [Fact]
    public void Zip_with_a_single_root_folder_is_unwrapped()
    {
        using var zip = Zip(("bao-cao-tuan/SKILL.md", Utf8(Md)), ("bao-cao-tuan/references/a.md", Utf8("a")));

        var result = SkillPackage.FromZip(zip);

        Assert.True(result.Success, string.Join("; ", result.Errors));
        Assert.Equal(["references/a.md"], result.Skill!.Files.Keys);
    }

    [Fact]
    public void Zip_slip_entry_is_rejected()
    {
        using var zip = Zip(("SKILL.md", Utf8(Md)), ("../../evil.md", Utf8("x")));

        Assert.False(SkillPackage.FromZip(zip).Success);
    }

    [Fact]
    public void Zip_bomb_is_stopped_by_bytes_actually_read()
    {
        var chunk = Utf8(new string('a', SkillPackage.MaxFileBytes - 10));
        using var zip = Zip(("SKILL.md", Utf8(Md)), ("a.md", chunk), ("b.md", chunk), ("c.md", chunk), ("d.md", chunk), ("e.md", chunk));

        var result = SkillPackage.FromZip(zip);

        Assert.False(result.Success);
        Assert.Contains(result.Errors, e => e.Contains("MB"));
    }

    [Fact]
    public void Zip_with_binary_file_is_rejected()
    {
        using var zip = Zip(("SKILL.md", Utf8(Md)), ("data.md", [0xFF, 0xFE, 0x00, 0x80]));

        Assert.Contains(SkillPackage.FromZip(zip).Errors, e => e.Contains("UTF-8"));
    }

    [Fact]
    public void Garbage_is_not_a_zip()
        => Assert.Contains("zip", SkillPackage.FromZip(new MemoryStream(Utf8("không phải zip"))).Errors.Single());

    [Fact]
    public void Diff_lists_added_removed_and_modified_files()
    {
        var from = new Dictionary<string, string> { ["a.md"] = "1", ["b.md"] = "2", ["c.md"] = "3" };
        var to = new Dictionary<string, string> { ["a.md"] = "1", ["b.md"] = "changed", ["d.md"] = "4" };

        var diff = SkillPackage.Diff(from, to);

        Assert.Equal(["d.md"], diff.Added);
        Assert.Equal(["c.md"], diff.Removed);
        Assert.Equal(["b.md"], diff.Modified);
        Assert.True(SkillPackage.Diff(from, from).IsEmpty);
    }
}
