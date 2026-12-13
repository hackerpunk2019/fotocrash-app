namespace FotoCrash.App.Models;

/// <summary>Stato licenza persistito in LocalAppData.</summary>
public sealed class LicenseState
{
    /// <summary>Fingerprint SHA-256 della chiave attivata (non la chiave in chiaro).</summary>
    public string? Fingerprint { get; set; }

    /// <summary>Utente a cui è intestata la licenza (e-mail / nominativo normalizzato).</summary>
    public string? UserId { get; set; }

    /// <summary>Funzionalità sbloccate (es. DANN).</summary>
    public List<string> Features { get; set; } = new();

    public DateTimeOffset? ActivatedUtc { get; set; }

    /// <summary>Scadenza (UTC). Chiavi e licenza valgono 1 anno.</summary>
    public DateTimeOffset? ExpiresUtc { get; set; }
}
