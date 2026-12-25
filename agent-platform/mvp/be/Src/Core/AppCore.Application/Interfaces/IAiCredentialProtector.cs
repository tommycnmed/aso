namespace AppCore.Application.Interfaces;

public interface IAiCredentialProtector
{
    string Protect(string plainText);

    string? Unprotect(string? cipher);

    string Hint(string plainText);
}
