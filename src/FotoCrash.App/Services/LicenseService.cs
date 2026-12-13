using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using FotoCrash.App.Models;

namespace FotoCrash.App.Services;

/// <summary>
/// Edizione Base = solo fascicolo sinistri.
/// Chiavi Premium: 1 anno, intestata all'utente (e-mail/nominativo), monouso.
/// </summary>
public sealed class LicenseService
{
    public const string FeatureDanneggiamenti = "DANN";
    public const string SupportEmail = "fernando.curzi@carabinieri.it";
    public const int ValidityYears = 1;

    public static string SupportMailto =>
        "mailto:fernando.curzi@carabinieri.it?subject=PhotoCrash%20-%20richiesta%20licenza%20danneggiamenti" +
        "&body=" + Uri.EscapeDataString(
            "Buongiorno,\n\nrichiedo la chiave per il modulo danneggiamenti.\n" +
            "E-mail / utente:\n" +
            "Nome e cognome:\n" +
            "Stazione / unità:\n\nGrazie.");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private static readonly CultureInfo It = CultureInfo.GetCultureInfo("it-IT");
    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

    private readonly string _path;
    private readonly string _usedKeysPath;
    private LicenseState _state;
    private List<UsedLicenseEntry> _usedKeys;

    public LicenseService(string? storePath = null, string? usedKeysPath = null)
    {
        _path = storePath ?? AppPaths.LicensePath;
        _usedKeysPath = usedKeysPath ?? DeriveUsedKeysPath(_path);
        _usedKeys = LoadUsedKeys();
        _state = Load();
        EnforceIntegrity();
    }

    public static LicenseService Current { get; } = new();

    public string? LicensedUserId => _state.UserId;
    public DateTimeOffset? ExpiresUtc => _state.ExpiresUtc;

    public bool IsExpired =>
        _state.ExpiresUtc is { } exp && DateTimeOffset.UtcNow.Date > exp.UtcDateTime.Date;

    public bool IsDanneggiamentiUnlocked =>
        !IsExpired && HasFeature(FeatureDanneggiamenti);

    public string EditionLabel =>
        IsDanneggiamentiUnlocked
            ? "Edizione completa"
            : IsExpired
                ? "Edizione Base (licenza scaduta)"
                : "Edizione Base (solo sinistri)";

    public string StatusText
    {
        get
        {
            if (IsDanneggiamentiUnlocked && _state.ExpiresUtc is { } exp)
            {
                var who = string.IsNullOrWhiteSpace(_state.UserId) ? "utente" : _state.UserId;
                return "Modulo danneggiamenti: attivo per " + who +
                       " fino al " + exp.ToLocalTime().ToString("dd/MM/yyyy", It) +
                       " (chiave monouso)";
            }

            if (IsExpired)
                return "Licenza scaduta (1 anno). Richiedi una nuova chiave a " + SupportEmail + ".";

            return "Modulo danneggiamenti: bloccato — chiave annuale monouso intestata all'utente (" +
                   SupportEmail + ")";
        }
    }

    public bool HasFeature(string feature) =>
        !IsExpired &&
        _state.Features.Any(f => string.Equals(f, feature, StringComparison.OrdinalIgnoreCase));

    public void Reload()
    {
        _usedKeys = LoadUsedKeys();
        _state = Load();
        EnforceIntegrity();
    }

    public bool TryActivate(string? rawKey, string? userId, out string message)
    {
        var user = NormalizeUserId(userId);
        if (string.IsNullOrWhiteSpace(user))
        {
            message = "Inserisci e-mail o nominativo dell'utente intestatario della chiave.";
            return false;
        }

        if (!TryParseAndValidate(rawKey, user, out var feature, out var fingerprint, out var expires, out var failReason))
        {
            message = string.IsNullOrWhiteSpace(failReason)
                ? "Chiave non valida. Controlla il codice o scrivi a " + SupportEmail + "."
                : failReason;
            return false;
        }

        var existing = _usedKeys.FirstOrDefault(u =>
            string.Equals(u.Fingerprint, fingerprint, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            if (!string.Equals(NormalizeUserId(existing.UserId), user, StringComparison.OrdinalIgnoreCase))
            {
                message = "Questa chiave è già stata attivata da un altro utente e non è più utilizzabile.";
                return false;
            }

            // Stesso utente: ripristino su altro PC / reinstallazione consentita.
        }
        else
        {
            _usedKeys.Add(new UsedLicenseEntry
            {
                Fingerprint = fingerprint,
                UserId = user,
                ActivatedUtc = DateTimeOffset.UtcNow,
                ExpiresUtc = expires
            });
            SaveUsedKeys();
        }

        if (!_state.Features.Contains(feature, StringComparer.OrdinalIgnoreCase))
            _state.Features.Add(feature.ToUpperInvariant());

        _state.Fingerprint = fingerprint;
        _state.UserId = user;
        _state.ActivatedUtc = DateTimeOffset.UtcNow;
        _state.ExpiresUtc = expires;
        Save(_state);

        var until = expires.ToLocalTime().ToString("dd/MM/yyyy", It);
        message =
            $"Licenza attivata per {user} fino al {until}. Chiave monouso consumata (non trasferibile ad altri utenti).";
        return true;
    }

    public void Clear()
    {
        _state = new LicenseState();
        Save(_state);
    }

    /// <summary>
    /// Genera una chiave: 1 anno, intestata all'utente, univoca (nonce), monouso.
    /// </summary>
    public static string GenerateKey(
        string userId,
        string feature = FeatureDanneggiamenti,
        DateTime? expiresUtc = null,
        string? nonce = null)
    {
        feature = (feature ?? FeatureDanneggiamenti).Trim().ToUpperInvariant();
        if (feature.Length is < 3 or > 6)
            throw new ArgumentException("Feature code non valido.", nameof(feature));

        var user = NormalizeUserId(userId);
        if (string.IsNullOrWhiteSpace(user))
            throw new ArgumentException("Indicare e-mail o nominativo utente.", nameof(userId));

        var userToken = HashUserToken(user);
        var n = string.IsNullOrWhiteSpace(nonce) ? RandomSerial(4) : NormalizeToken(nonce);
        if (n.Length != 4)
            throw new ArgumentException("Il nonce deve essere di 4 caratteri.", nameof(nonce));

        var expDate = (expiresUtc ?? DateTime.UtcNow.Date.AddYears(ValidityYears)).Date;
        var expToken = expDate.ToString("yyMMdd", CultureInfo.InvariantCulture);
        var sig = ComputeSignature(feature, userToken, expToken, n)[..8];
        return $"PC-{feature}-{expToken}-{Chunk4(userToken)}-{n}-{Chunk4(sig)}";
    }

    public static bool TryParseAndValidate(
        string? rawKey,
        string? userId,
        out string feature,
        out string fingerprint,
        out DateTimeOffset expiresUtc,
        out string failReason)
    {
        feature = string.Empty;
        fingerprint = string.Empty;
        expiresUtc = default;
        failReason = string.Empty;

        if (string.IsNullOrWhiteSpace(rawKey))
        {
            failReason = "Inserisci una chiave di licenza.";
            return false;
        }

        var user = NormalizeUserId(userId);
        if (string.IsNullOrWhiteSpace(user))
        {
            failReason = "Inserisci e-mail o nominativo utente.";
            return false;
        }

        var compact = NormalizeToken(rawKey);
        // PC + FEATURE + YYMMDD + USERTOKEN8 + NONCE4 + SIG8
        var match = Regex.Match(compact, @"^PC([A-Z0-9]{3,6})(\d{6})([A-Z0-9]{8})([A-Z0-9]{4})([A-Z0-9]{8})$");
        if (!match.Success)
        {
            failReason =
                "Formato chiave non riconosciuto. Serve una chiave nuova (monouso, intestata all'utente, validità 1 anno).";
            return false;
        }

        feature = match.Groups[1].Value;
        var expToken = match.Groups[2].Value;
        var userTokenInKey = match.Groups[3].Value;
        var nonce = match.Groups[4].Value;
        var sig = match.Groups[5].Value;

        if (!DateTime.TryParseExact(
                expToken,
                "yyMMdd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var expDate))
        {
            failReason = "Data di scadenza nella chiave non valida.";
            return false;
        }

        expiresUtc = new DateTimeOffset(DateTime.SpecifyKind(expDate.Date, DateTimeKind.Utc));

        var expected = ComputeSignature(feature, userTokenInKey, expToken, nonce);
        if (!FixedTimeEquals(sig, expected[..8]))
        {
            failReason = "Chiave non valida. Controlla il codice o scrivi a " + SupportEmail + ".";
            return false;
        }

        if (DateTime.UtcNow.Date > expDate.Date)
        {
            failReason = "Chiave scaduta (validità 1 anno). Richiedi un nuovo codice a " + SupportEmail + ".";
            return false;
        }

        var userToken = HashUserToken(user);
        if (!string.Equals(userTokenInKey, userToken, StringComparison.OrdinalIgnoreCase))
        {
            failReason =
                "Questa chiave è intestata a un altro utente. " +
                "Inserisci la stessa e-mail/nominativo usata nella richiesta a " + SupportEmail + ".";
            return false;
        }

        fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(compact)));
        return true;
    }

    public static string NormalizeUserId(string? userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
            return string.Empty;
        var s = userId.Trim().ToLowerInvariant();
        while (s.Contains("  ", StringComparison.Ordinal))
            s = s.Replace("  ", " ", StringComparison.Ordinal);
        return s;
    }

    public static string HashUserToken(string normalizedUserId) =>
        ToBase32(SHA256.HashData(Encoding.UTF8.GetBytes("PhotoCrash|user|" + NormalizeUserId(normalizedUserId))), 8);

    private void EnforceIntegrity()
    {
        if (!IsExpired || _state.Features.Count == 0)
            return;
        _state.Features = new List<string>();
        Save(_state);
    }

    private LicenseState Load()
    {
        try
        {
            AppPaths.EnsureDirectories();
            if (!File.Exists(_path))
                return new LicenseState();
            return JsonSerializer.Deserialize<LicenseState>(File.ReadAllText(_path), JsonOptions)
                   ?? new LicenseState();
        }
        catch
        {
            return new LicenseState();
        }
    }

    private void Save(LicenseState state)
    {
        AppPaths.EnsureDirectories();
        var dir = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(_path, JsonSerializer.Serialize(state, JsonOptions));
        _state = state;
    }

    private List<UsedLicenseEntry> LoadUsedKeys()
    {
        try
        {
            if (!File.Exists(_usedKeysPath))
                return new List<UsedLicenseEntry>();
            return JsonSerializer.Deserialize<List<UsedLicenseEntry>>(
                       File.ReadAllText(_usedKeysPath), JsonOptions)
                   ?? new List<UsedLicenseEntry>();
        }
        catch
        {
            return new List<UsedLicenseEntry>();
        }
    }

    private void SaveUsedKeys()
    {
        var dir = Path.GetDirectoryName(_usedKeysPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(_usedKeysPath, JsonSerializer.Serialize(_usedKeys, JsonOptions));
    }

    private static string DeriveUsedKeysPath(string licensePath)
    {
        var dir = Path.GetDirectoryName(licensePath) ?? AppPaths.DataDirectory;
        return Path.Combine(dir, "used-keys.json");
    }

    private static string ComputeSignature(string feature, string userToken, string expiryYyMmDd, string nonce)
    {
        var payload = Encoding.UTF8.GetBytes(
            $"PhotoCrash|v4|{feature}|{userToken}|{expiryYyMmDd}|{nonce}|{ValidityYears}y|user-bound|single-use");
        using var hmac = new HMACSHA256(GetSecret());
        return ToBase32(hmac.ComputeHash(payload), 10);
    }

    private static byte[] GetSecret()
    {
        var obfuscated = new byte[]
        {
            0x0A, 0x35, 0x2E, 0x28, 0x17, 0x1C, 0x39, 0x2B,
            0x0F, 0x34, 0x2A, 0x1E, 0x16, 0x3B, 0x09, 0x2C,
            0x1A, 0x37, 0x0B, 0x30, 0x2F, 0x18, 0x3C, 0x14,
            0x21, 0x0D, 0x36, 0x1F, 0x12, 0x3A, 0x08, 0x25
        };
        var key = new byte[obfuscated.Length];
        for (var i = 0; i < obfuscated.Length; i++)
            key[i] = (byte)(obfuscated[i] ^ 0x5A);
        return key;
    }

    private static string RandomSerial(int length)
    {
        Span<byte> bytes = stackalloc byte[length];
        RandomNumberGenerator.Fill(bytes);
        var chars = new char[length];
        for (var i = 0; i < length; i++)
            chars[i] = Alphabet[bytes[i] % Alphabet.Length];
        return new string(chars);
    }

    private static string ToBase32(byte[] data, int charCount)
    {
        var chars = new char[charCount];
        var acc = 0;
        var bits = 0;
        var idx = 0;
        foreach (var b in data)
        {
            acc = (acc << 8) | b;
            bits += 8;
            while (bits >= 5 && idx < charCount)
            {
                bits -= 5;
                chars[idx++] = Alphabet[(acc >> bits) & 31];
            }

            if (idx >= charCount)
                break;
        }

        while (idx < charCount)
            chars[idx++] = Alphabet[0];
        return new string(chars);
    }

    private static string NormalizeToken(string value)
    {
        var sb = new StringBuilder(value.Length);
        foreach (var c in value.ToUpperInvariant())
        {
            if (c is '-' or ' ' or '_')
                continue;
            sb.Append(c switch
            {
                'I' => '1',
                'L' => '1',
                'O' => '0',
                'U' => 'V',
                _ => c
            });
        }

        return sb.ToString();
    }

    private static string Chunk4(string value)
    {
        if (value.Length != 8)
            return value;
        return $"{value[..4]}-{value[4..]}";
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        if (a.Length != b.Length)
            return false;
        var diff = 0;
        for (var i = 0; i < a.Length; i++)
            diff |= a[i] ^ b[i];
        return diff == 0;
    }
}
