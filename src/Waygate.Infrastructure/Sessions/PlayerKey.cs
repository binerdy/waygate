using System.Security.Cryptography;

namespace Waygate.Infrastructure.Sessions;

public static class PlayerKey
{
    public static string New()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP521);
        return Convert.ToBase64String(key.ExportPkcs8PrivateKey());
    }

    public static string PublicPart(string privateKey)
    {
        using var key = Open(privateKey);
        return Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
    }

    public static string Sign(string privateKey, byte[] statement)
    {
        using var key = Open(privateKey);
        return Convert.ToBase64String(key.SignData(statement, HashAlgorithmName.SHA512));
    }

    private static ECDsa Open(string privateKey)
    {
        var key = ECDsa.Create();
        key.ImportPkcs8PrivateKey(Convert.FromBase64String(privateKey), out _);
        return key;
    }
}
