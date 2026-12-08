namespace PressingManager.Infrastructure.Services;

/// <summary>Logo du pressing (image PNG intégrée à l'assembly), utilisé comme cachet sur les tickets et reçus PDF.</summary>
public static class PressingStamp
{
    private const string ResourceName = "PressingManager.Infrastructure.PressingStamp.png";
    private static readonly Lazy<byte[]> Bytes = new(Load);

    public static byte[] Png => Bytes.Value;

    private static byte[] Load()
    {
        using var stream = typeof(PressingStamp).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException("Le logo du cachet (PressingStamp.png) est introuvable dans l'assembly.");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }
}
