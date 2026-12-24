using System.Security.Cryptography;

namespace Waygate.Core.Dice;

public sealed class CryptoDiceSource : IDiceSource
{
    public int Roll(int sides) => RandomNumberGenerator.GetInt32(1, sides + 1);
}
