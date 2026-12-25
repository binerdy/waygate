using System.Security.Cryptography;
using System.Text;

namespace Waygate.Infrastructure.Hosting;

// Bound to one question of one invitation, so neither a listener nor another host can use it again.
public static class JoinProof
{
    private const int MaxKeyLength = 400;
    private const string CurveId = "1.3.132.0.35";

    public static byte[] Statement(string challenge, string inviteSecret, string memberId, string publicKey) =>
        Encoding.UTF8.GetBytes(string.Join('\n', "waygate-join", challenge, Secrets.Hash(inviteSecret), memberId, publicKey));

    public static bool IsSignedBy(string publicKey, byte[] statement, string? signature)
    {
        if (publicKey.Length is 0 or > MaxKeyLength || signature is null)
        {
            return false;
        }

        try
        {
            using var key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(publicKey), out _);
            return key.ExportParameters(false).Curve.Oid.Value == CurveId && key.VerifyData(statement, Convert.FromBase64String(signature), HashAlgorithmName.SHA512);
        }
        catch (Exception exception) when (exception is FormatException or CryptographicException)
        {
            return false;
        }
    }

    // Players from before the key pairs are recognized without their old secret ever being sent again.
    public static string ForOldSecret(byte[] statement, string secretHash) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secretHash), statement));

    public static bool IsFromOldSecret(byte[] statement, string secretHash, string? proof) =>
        secretHash.Length > 0 && proof is not null &&
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(ForOldSecret(statement, secretHash)), Encoding.UTF8.GetBytes(proof));
}
