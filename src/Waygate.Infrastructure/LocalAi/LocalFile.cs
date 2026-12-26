namespace Waygate.Infrastructure.LocalAi;

// One exact file of a model; "option" tells the program what it is for.
public sealed record LocalFile(Uri Address, string Sha256, long Size, string Option)
{
    public string Name => Path.GetFileName(this.Address.LocalPath);
}
