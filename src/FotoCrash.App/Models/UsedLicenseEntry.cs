namespace FotoCrash.App.Models;

/// <summary>Chiave già consumata (monouso): legata all'utente, non trasferibile ad altri.</summary>
public sealed class UsedLicenseEntry
{
    public string Fingerprint { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public DateTimeOffset ActivatedUtc { get; set; }
    public DateTimeOffset ExpiresUtc { get; set; }
}
