namespace Waygate.Infrastructure.Storage;

#pragma warning disable CA1819 // Raw picture bytes are handed straight to decoders and HTTP responses.
public sealed record PictureContent(string MediaType, byte[] Bytes);
#pragma warning restore CA1819
