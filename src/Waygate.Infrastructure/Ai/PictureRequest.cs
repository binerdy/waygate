namespace Waygate.Infrastructure.Ai;

internal sealed record PictureRequest(string Model, string Prompt, int N = 1);
