using System.Data;
using Microsoft.Data.Sqlite;

namespace KepezDepoTakip;

public record Item(long Id, string Name)
{
    public override string ToString() => Name;
}

/// <summary>Tüm veritabanı işlemleri burada.</summary>
public partial class Database
{
    public static readonly string[] Statuses = { "Depoda", "Zimmetli", "Arızalı", "Hurda" };

    /// <summary>Serbest metin alanları: sütun adı ve ekranda görünen başlık.</summary>
    public static readonly (string Column, string Label)[] TextFields =
    {
        ("SerialNo", "Seri No"), ("Barcode", "Barkod No"), ("Brand", "Marka"), ("Model", "Model"),
        ("AssignedTo", "Zimmetli Personel"), ("Location", "Lokasyon / Raf"),
        ("Cpu", "İşlemci"), ("Gpu", "Ekran Kartı"), ("NetworkCard", "Ağ Kartı"),
        ("Ram", "RAM Kapasitesi"), ("RamMhz", "RAM MHz"), ("RamType", "RAM Cinsi"),
        ("DiskType", "Disk Cinsi"), ("DiskCapacity", "Disk Kapasitesi"), ("Disk2", "İkinci Disk"),
        ("Note", "Açıklama")
    };

    private readonly string _connectionString;

    /// <summary>Hareket geçmişine yazılan giriş yapmış kullanıcı.</summary>
    public string CurrentUser { get; set; } = "";

    public Database(string path)
    {
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            ForeignKeys = true,
            Pooling = false
        }.ToString();
        Initialize();
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    private static SqliteCommand Command(SqliteConnection connection, string sql, params (string Name, object? Value)[] args)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in args)
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return command;
    }

    // DataTable.Load kullanılmıyor: birleştirilen sütunlardaki UNIQUE kısıtlarını da kopyalayabiliyor.
    private static DataTable ToTable(SqliteDataReader reader)
    {
        var table = new DataTable();
        for (int i = 0; i < reader.FieldCount; i++)
            table.Columns.Add(reader.GetName(i), reader.GetName(i) == "Id" ? typeof(long) : typeof(string));
        while (reader.Read())
        {
            var row = table.NewRow();
            for (int i = 0; i < reader.FieldCount; i++)
                row[i] = reader.IsDBNull(i) ? DBNull.Value : reader.GetValue(i);
            table.Rows.Add(row);
        }
        return table;
    }

    private void Initialize()
    {
        using var connection = Open();
        bool isNew = (long)Command(connection,
            "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='Devices'").ExecuteScalar()! == 0;

        var textColumns = string.Join(",\n",
            TextFields.Select(f => f.Column == "SerialNo" ? "SerialNo TEXT NOT NULL UNIQUE" : $"{f.Column} TEXT"));

        Command(connection, $"""
            CREATE TABLE IF NOT EXISTS DeviceTypes (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL UNIQUE);
            CREATE TABLE IF NOT EXISTS Departments (Id INTEGER PRIMARY KEY, Name TEXT NOT NULL UNIQUE);
            CREATE TABLE IF NOT EXISTS Devices (
                Id INTEGER PRIMARY KEY,
                TypeId INTEGER NOT NULL REFERENCES DeviceTypes(Id),
                DepartmentId INTEGER REFERENCES Departments(Id),
                Status TEXT NOT NULL,
                {textColumns}
            );
            CREATE TABLE IF NOT EXISTS History (
                Id INTEGER PRIMARY KEY,
                Date TEXT NOT NULL,
                SerialNo TEXT NOT NULL,
                Action TEXT NOT NULL,
                Detail TEXT,
                UserName TEXT
            );
            CREATE TABLE IF NOT EXISTS Repairs (
                Id INTEGER PRIMARY KEY,
                DeviceId INTEGER NOT NULL REFERENCES Devices(Id) ON DELETE CASCADE,
                FaultDate TEXT NOT NULL,
                Fault TEXT NOT NULL,
                SentDate TEXT,
                ReturnDate TEXT,
                Work TEXT
            );
            CREATE TABLE IF NOT EXISTS Supplies (
                Id INTEGER PRIMARY KEY,
                Name TEXT NOT NULL UNIQUE,
                Quantity INTEGER NOT NULL CHECK (Quantity >= 0),
                Critical INTEGER NOT NULL
            );
            CREATE TABLE IF NOT EXISTS Users (
                Id INTEGER PRIMARY KEY,
                Name TEXT NOT NULL UNIQUE,
                Salt BLOB NOT NULL,
                Hash BLOB NOT NULL,
                Role TEXT NOT NULL
            );
            """).ExecuteNonQuery();

        // Önceki sürümle açılmış veritabanında garanti sütunu yoktur.
        if ((long)Command(connection, "SELECT COUNT(*) FROM pragma_table_info('Devices') WHERE name='WarrantyEnd'").ExecuteScalar()! == 0)
            Command(connection, "ALTER TABLE Devices ADD COLUMN WarrantyEnd TEXT").ExecuteNonQuery();

        if (!isNew) return;

        // Örnek başlangıç verileri; uygulamadan eklenip silinebilir.
        foreach (var name in new[] { "Bilgisayar Kasası", "Dizüstü Bilgisayar", "Monitör", "Yazıcı", "Tarayıcı", "Ağ Cihazı", "Diğer" })
            Command(connection, "INSERT INTO DeviceTypes (Name) VALUES ($n)", ("$n", name)).ExecuteNonQuery();

        foreach (var name in new[] { "Bilgi İşlem Müdürlüğü", "Destek Hizmetleri Müdürlüğü", "Fen İşleri Müdürlüğü", "İmar ve Şehircilik Müdürlüğü", "Mali Hizmetler Müdürlüğü", "Yazı İşleri Müdürlüğü" })
            Command(connection, "INSERT INTO Departments (Name) VALUES ($n)", ("$n", name)).ExecuteNonQuery();
    }

    /// <summary>table yalnızca "DeviceTypes" veya "Departments" olur (kullanıcı girdisi değildir).</summary>
    public List<Item> GetItems(string table)
    {
        using var connection = Open();
        using var reader = Command(connection, $"SELECT Id, Name FROM {table} ORDER BY Name").ExecuteReader();
        var items = new List<Item>();
        while (reader.Read())
            items.Add(new Item(reader.GetInt64(0), reader.GetString(1)));
        return items;
    }

    public void AddItem(string table, string name)
    {
        using var connection = Open();
        Command(connection, $"INSERT INTO {table} (Name) VALUES ($n)", ("$n", name)).ExecuteNonQuery();
    }

    /// <summary>Kayıt bir cihazda kullanılıyorsa yabancı anahtar hatası fırlatır.</summary>
    public void DeleteItem(string table, long id)
    {
        using var connection = Open();
        Command(connection, $"DELETE FROM {table} WHERE Id=$id", ("$id", id)).ExecuteNonQuery();
    }

    public DataTable GetDevices()
    {
        using var connection = Open();
        var columns = string.Join(", ", TextFields.Select(f => $"d.{f.Column} AS \"{f.Label}\""));
        using var reader = Command(connection, $"""
            SELECT d.Id, t.Name AS "Cihaz Tipi", d.Status AS "Durum", p.Name AS "Müdürlük", d.WarrantyEnd AS "Garanti Bitişi", {columns}
            FROM Devices d
            JOIN DeviceTypes t ON t.Id = d.TypeId
            LEFT JOIN Departments p ON p.Id = d.DepartmentId
            ORDER BY d.Id DESC
            """).ExecuteReader();
        return ToTable(reader);
    }

    public Dictionary<string, object?> GetDevice(long id)
    {
        using var connection = Open();
        using var reader = Command(connection, "SELECT * FROM Devices WHERE Id=$id", ("$id", id)).ExecuteReader();
        if (!reader.Read()) throw new InvalidOperationException("Cihaz bulunamadı.");
        var values = new Dictionary<string, object?>();
        for (int i = 0; i < reader.FieldCount; i++)
            values[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
        return values;
    }

    /// <summary>id null ise yeni kayıt ekler, değilse günceller.</summary>
    public void SaveDevice(long? id, IReadOnlyDictionary<string, object?> values)
    {
        var columns = new[] { "TypeId", "DepartmentId", "Status", "WarrantyEnd" }.Concat(TextFields.Select(f => f.Column)).ToArray();
        var args = columns.Select(c => ("$" + c, values[c])).Append(("$Id", (object?)id)).ToArray();
        var sql = id is null
            ? $"INSERT INTO Devices ({string.Join(",", columns)}) VALUES ({string.Join(",", columns.Select(c => "$" + c))})"
            : $"UPDATE Devices SET {string.Join(",", columns.Select(c => $"{c}=${c}"))} WHERE Id=$Id";

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        Command(connection, sql, args).ExecuteNonQuery();
        Log(connection, (string)values["SerialNo"]!, id is null ? "Eklendi" : "Güncellendi",
            $"Durum: {values["Status"]}, Personel: {values["AssignedTo"] ?? "-"}");
        transaction.Commit();
    }

    public void DeleteDevice(long id)
    {
        var serialNo = (string)GetDevice(id)["SerialNo"]!;
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        Command(connection, "DELETE FROM Devices WHERE Id=$id", ("$id", id)).ExecuteNonQuery();
        Log(connection, serialNo, "Silindi", null);
        transaction.Commit();
    }

    private void Log(SqliteConnection connection, string serialNo, string action, string? detail) =>
        Command(connection, "INSERT INTO History (Date, SerialNo, Action, Detail, UserName) VALUES ($d, $s, $a, $t, $u)",
            ("$d", DateTime.Now.ToString("yyyy-MM-dd HH:mm")), ("$s", serialNo), ("$a", action), ("$t", detail), ("$u", CurrentUser))
            .ExecuteNonQuery();

    public DataTable GetHistory()
    {
        using var connection = Open();
        using var reader = Command(connection,
            "SELECT Date AS \"Tarih\", SerialNo AS \"Seri No / Malzeme\", Action AS \"İşlem\", Detail AS \"Ayrıntı\", UserName AS \"Kullanıcı\" FROM History ORDER BY Id DESC").ExecuteReader();
        return ToTable(reader);
    }
}
