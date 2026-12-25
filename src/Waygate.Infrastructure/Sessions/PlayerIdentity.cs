namespace Waygate.Infrastructure.Sessions;

public sealed record PlayerIdentity(string MemberId, string PrivateKey, string Name, string DiceSkinId, string OldSecret = "")
{
    public override string ToString() => $"{this.Name} ({this.MemberId})";
}
