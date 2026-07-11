using System.Security.Cryptography;
using System.Text.Json;
using Eteon.Shared;

namespace Eteon.Server.Accounts;

public sealed class AccountRecord
{
    public string Username { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Salt { get; set; } = "";
    public int Money { get; set; } = GameConstants.StartingMoney;
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime LastLoginUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Хранилище аккаунтов: JSON-файл на диске, пароли — PBKDF2 (SHA-256, 100k итераций).
/// Для MVP этого достаточно; при росте нагрузки заменяется на PostgreSQL
/// без изменения остального кода (интерфейс тот же).
/// </summary>
public sealed class AccountStore
{
    private const int Pbkdf2Iterations = 100_000;
    private const int SaltSize = 16;
    private const int HashSize = 32;

    private readonly string _filePath;
    private readonly object _lock = new();
    private readonly Dictionary<string, AccountRecord> _accounts = new(StringComparer.OrdinalIgnoreCase);

    public AccountStore(string dataDirectory)
    {
        Directory.CreateDirectory(dataDirectory);
        _filePath = Path.Combine(dataDirectory, "accounts.json");
        LoadFromDisk();
    }

    public bool TryRegister(string username, string password, out string error)
    {
        error = "";
        username = username.Trim();

        if (username.Length is < GameConstants.MinUsernameLength or > GameConstants.MaxUsernameLength)
        {
            error = $"Имя должно быть от {GameConstants.MinUsernameLength} до {GameConstants.MaxUsernameLength} символов.";
            return false;
        }
        if (!username.All(c => char.IsLetterOrDigit(c) || c == '_'))
        {
            error = "Имя может содержать только буквы, цифры и «_».";
            return false;
        }
        if (password.Length < GameConstants.MinPasswordLength)
        {
            error = $"Пароль должен быть не короче {GameConstants.MinPasswordLength} символов.";
            return false;
        }

        lock (_lock)
        {
            if (_accounts.ContainsKey(username))
            {
                error = "Такое имя уже занято.";
                return false;
            }

            var salt = RandomNumberGenerator.GetBytes(SaltSize);
            var record = new AccountRecord
            {
                Username = username,
                Salt = Convert.ToBase64String(salt),
                PasswordHash = Convert.ToBase64String(HashPassword(password, salt)),
            };
            _accounts[username] = record;
            SaveToDiskLocked();
        }
        return true;
    }

    public bool TryAuthenticate(string username, string password, out AccountRecord? account, out string error)
    {
        error = "";
        lock (_lock)
        {
            if (!_accounts.TryGetValue(username.Trim(), out account))
            {
                error = "Аккаунт не найден.";
                return false;
            }

            var salt = Convert.FromBase64String(account.Salt);
            var expected = Convert.FromBase64String(account.PasswordHash);
            var actual = HashPassword(password, salt);
            if (!CryptographicOperations.FixedTimeEquals(expected, actual))
            {
                account = null;
                error = "Неверный пароль.";
                return false;
            }

            account.LastLoginUtc = DateTime.UtcNow;
            SaveToDiskLocked();
            return true;
        }
    }

    /// <summary>Достаёт аккаунт без проверки пароля — только для внутренних нужд сервера.</summary>
    public bool TryGetAccount(string username, out AccountRecord? account)
    {
        lock (_lock)
        {
            return _accounts.TryGetValue(username.Trim(), out account);
        }
    }

    public void SaveAccount(AccountRecord account)
    {
        lock (_lock)
        {
            _accounts[account.Username] = account;
            SaveToDiskLocked();
        }
    }

    private static byte[] HashPassword(string password, byte[] salt)
        => Rfc2898DeriveBytes.Pbkdf2(password, salt, Pbkdf2Iterations, HashAlgorithmName.SHA256, HashSize);

    private void LoadFromDisk()
    {
        if (!File.Exists(_filePath))
            return;

        var json = File.ReadAllText(_filePath);
        var list = JsonSerializer.Deserialize<List<AccountRecord>>(json) ?? new List<AccountRecord>();
        foreach (var record in list)
            _accounts[record.Username] = record;
    }

    private void SaveToDiskLocked()
    {
        var json = JsonSerializer.Serialize(_accounts.Values.ToList(),
            new JsonSerializerOptions { WriteIndented = true });
        // Атомарная запись: сначала во временный файл, затем переименование.
        var tmp = _filePath + ".tmp";
        File.WriteAllText(tmp, json);
        File.Move(tmp, _filePath, overwrite: true);
    }
}
