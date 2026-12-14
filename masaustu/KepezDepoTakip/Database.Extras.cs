using System.Data;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace KepezDepoTakip;

public record User(long Id, string Name, string Role)
{
    public const string Admin = "Yönetici";
    public const string Staff = "Personel";
    public bool IsAdmin => Role == Admin;
}

/// <summary>Kullanıcılar, sarf malzemeleri ve yedekleme.</summary>
public partial class Database
{
    private const int Iterations = 600_000;

    private static byte[] Hash(string password, byte[] salt) =>
        Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32);

    public bool HasUsers()
    {
        using var connection = Open();
        return (long)Command(connection, "SELECT COUNT(*) FROM Users").ExecuteScalar()! > 0;
    }

    public void AddUser(string name, string password, string role)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        using var connection = Open();
        Command(connection, "INSERT INTO Users (Name, Salt, Hash, Role) VALUES ($n, $s, $h, $r)",
            ("$n", name), ("$s", salt), ("$h", Hash(password, salt)), ("$r", role)).ExecuteNonQuery();
    }

    /// <summary>Ad veya şifre yanlışsa null döner.</summary>
    public User? Login(string name, string password)
    {
        using var connection = Open();
        using var reader = Command(connection, "SELECT Id, Name, Role, Salt, Hash FROM Users WHERE Name=$n", ("$n", name)).ExecuteReader();
        if (!reader.Read()) return null;
        var hash = Hash(password, (byte[])reader["Salt"]);
        return CryptographicOperations.FixedTimeEquals(hash, (byte[])reader["Hash"])
            ? new User(reader.GetInt64(0), reader.GetString(1), reader.GetString(2))
            : null;
    }

    public void SetPassword(long userId, string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        using var connection = Open();
        Command(connection, "UPDATE Users SET Salt=$s, Hash=$h WHERE Id=$id",
            ("$s", salt), ("$h", Hash(password, salt)), ("$id", userId)).ExecuteNonQuery();
    }

    public List<User> GetUsers()
    {
        using var connection = Open();
        using var reader = Command(connection, "SELECT Id, Name, Role FROM Users ORDER BY Name").ExecuteReader();
        var users = new List<User>();
        while (reader.Read())
            users.Add(new User(reader.GetInt64(0), reader.GetString(1), reader.GetString(2)));
        return users;
    }

    public void DeleteUser(long id)
    {
        using var connection = Open();
        Command(connection, "DELETE FROM Users WHERE Id=$id", ("$id", id)).ExecuteNonQuery();
    }

    public DataTable GetSupplies()
    {
        using var connection = Open();
        using var reader = Command(connection,
            "SELECT Id, Name AS \"Malzeme\", Quantity AS \"Adet\", Critical AS \"Kritik Seviye\" FROM Supplies ORDER BY Name").ExecuteReader();
        return ToTable(reader);
    }

    public int LowSupplyCount()
    {
        using var connection = Open();
        return (int)(long)Command(connection, "SELECT COUNT(*) FROM Supplies WHERE Quantity <= Critical").ExecuteScalar()!;
    }

    public void AddSupply(string name, int quantity, int critical)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        Command(connection, "INSERT INTO Supplies (Name, Quantity, Critical) VALUES ($n, $q, $c)",
            ("$n", name), ("$q", quantity), ("$c", critical)).ExecuteNonQuery();
        Log(connection, name, "Malzeme eklendi", $"Adet: {quantity}");
        transaction.Commit();
    }

    /// <summary>change artı ise giriş, eksi ise çıkış. Stok yetmiyorsa false döner.</summary>
    public bool MoveSupply(long id, string name, int change, string note)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        int changed = Command(connection, "UPDATE Supplies SET Quantity = Quantity + $d WHERE Id=$id AND Quantity + $d >= 0",
            ("$d", change), ("$id", id)).ExecuteNonQuery();
        if (changed == 0) return false;
        Log(connection, name, change > 0 ? "Stok girişi" : "Stok çıkışı",
            $"Adet: {Math.Abs(change)}" + (note.Length > 0 ? $", {note}" : ""));
        transaction.Commit();
        return true;
    }

    public void DeleteSupply(long id, string name)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        Command(connection, "DELETE FROM Supplies WHERE Id=$id", ("$id", id)).ExecuteNonQuery();
        Log(connection, name, "Malzeme silindi", null);
        transaction.Commit();
    }

    /// <summary>Veritabanını "yedek" klasörüne kopyalar, en yeni 10 kopyayı tutar.</summary>
    public static void Backup(string path)
    {
        if (!File.Exists(path)) return;
        var folder = Path.Combine(Path.GetDirectoryName(path)!, "yedek");
        Directory.CreateDirectory(folder);
        var target = Path.Combine(folder, $"depo-{DateTime.Now:yyyyMMdd-HHmmss}.sqlite");

        // BackupDatabase, henüz ana dosyaya yazılmamış (WAL) kayıtları da alır.
        using (var source = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()))
        using (var destination = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = target, Pooling = false }.ToString()))
        {
            source.Open();
            destination.Open();
            source.BackupDatabase(destination);
        }

        foreach (var old in Directory.GetFiles(folder, "depo-*.sqlite").OrderByDescending(f => f).Skip(10))
            File.Delete(old);
    }
}
