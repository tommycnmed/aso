using AppCore.Application.Features.Connections;

namespace AppCore.Application.Tests.Connections;

public class LarkSourceRefTests
{
    [Theory]
    [InlineData("https://cnmedgroup.sg.larksuite.com/wiki/CdOEwhXHhizrbnkj0atlnIxAg3d?table=tblG7jp8fYBbY1H6&view=vewY9Z0FRK",
        LarkSourceKind.Wiki, "CdOEwhXHhizrbnkj0atlnIxAg3d")]
    [InlineData("https://cnmedgroup.sg.larksuite.com/base/KOJdbVxYzAbCdEf?table=tbl9qfrE4t1BGyAj", LarkSourceKind.Base, "KOJdbVxYzAbCdEf")]
    [InlineData("cnmedgroup.sg.larksuite.com/base/KOJdbVxYzAbCdEf", LarkSourceKind.Base, "KOJdbVxYzAbCdEf")]
    [InlineData("https://abc.feishu.cn/drive/folder/fldcnXyZ123456", LarkSourceKind.Folder, "fldcnXyZ123456")]
    [InlineData("https://abc.larksuite.com/sheets/shtcnAbC123456#gid=0", LarkSourceKind.Sheet, "shtcnAbC123456")]
    [InlineData("  KOJdbVxYzAbCdEf  ", LarkSourceKind.Unknown, "KOJdbVxYzAbCdEf")]
    public void Parses_ids_and_urls(string input, LarkSourceKind kind, string token)
    {
        Assert.True(LarkSourceRef.TryParse(input, out var source, out var error), error);
        Assert.Equal(new LarkSourceRef(kind, token), source);
    }

    [Theory]
    [InlineData("https://abc.larksuite.com/docx/AbCdEf123456")]
    [InlineData("https://abc.larksuite.com/wiki/settings/123456")]
    [InlineData("token có dấu cách")]
    [InlineData("")]
    public void Rejects_unsupported_input(string input)
    {
        Assert.False(LarkSourceRef.TryParse(input, out _, out var error));
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void Validation_applies_to_lark_only()
    {
        Assert.Null(LarkSourceRef.ValidationError("tiktok", "not a token"));
        Assert.Null(LarkSourceRef.ValidationError("lark", null));
        Assert.NotNull(LarkSourceRef.ValidationError("lark", "not a token"));
    }
}
