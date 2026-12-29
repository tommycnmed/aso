using System.Runtime.CompilerServices;

namespace AppCore.Application.Tests;

internal static class TestSetup
{
    [ModuleInitializer]
    public static void Init()
    {
#pragma warning disable CS0618 // GlobalTypeMapper được dùng giống ứng dụng chính
        Npgsql.NpgsqlConnection.GlobalTypeMapper.EnableDynamicJson();
#pragma warning restore CS0618
    }
}
