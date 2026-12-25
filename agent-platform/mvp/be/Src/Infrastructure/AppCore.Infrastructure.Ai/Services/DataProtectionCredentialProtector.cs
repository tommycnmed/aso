using System;
using AppCore.Application.Interfaces;
using Microsoft.AspNetCore.DataProtection;

namespace AppCore.Infrastructure.Ai.Services;

public class DataProtectionCredentialProtector : IAiCredentialProtector
{
    private const string ProtectorPurpose = "AgentPlatform.AiProviderKeys.v1";

    private readonly IDataProtector _protector;

    public DataProtectionCredentialProtector(IDataProtectionProvider provider)
    {
        _protector = provider.CreateProtector(ProtectorPurpose);
    }

    public string Protect(string plainText) => _protector.Protect(plainText);

    public string? Unprotect(string? cipher)
    {
        if (string.IsNullOrWhiteSpace(cipher))
            return null;

        try
        {
            return _protector.Unprotect(cipher);
        }
        catch
        {
            return null;
        }
    }

    public string Hint(string plainText)
    {
        var length = Math.Min(4, plainText.Length);
        return plainText[^length..];
    }
}
