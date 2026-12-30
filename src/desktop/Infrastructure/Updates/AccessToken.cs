using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace EmulaGames.Infrastructure.Updates;

// O código fica cifrado para o usuário do Windows e nunca é enviado de volta à interface.
internal sealed class AccessToken
{
    private readonly string file;
    public string? Value { get; private set; }

    public AccessToken(string file)
    {
        this.file = file;
        try { Value = Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(file), null, DataProtectionScope.CurrentUser)); }
        // A missing or unreadable file only means that the code has to be entered again.
        catch (Exception error) when (Files.IsAccessError(error) || error is CryptographicException) { }
    }

    public void Set(string? input)
    {
        var token = input?.Trim() ?? "";
        if (!Regex.IsMatch(token, @"^[A-Za-z0-9_]{20,255}\z")) throw new ArgumentException("O código de acesso do GitHub tem um formato inválido.");
        byte[] encrypted;
        try { encrypted = ProtectedData.Protect(Encoding.UTF8.GetBytes(token), null, DataProtectionScope.CurrentUser); }
        catch (CryptographicException error) { throw new InvalidOperationException("O Windows não permitiu guardar o código com segurança.", error); }
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllBytes(file, encrypted);
        Value = token;
    }

    public void Clear()
    {
        File.Delete(file);
        Value = null;
    }
}
