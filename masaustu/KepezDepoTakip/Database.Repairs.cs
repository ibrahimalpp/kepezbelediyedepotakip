using System.Data;
using Microsoft.Data.Sqlite;

namespace KepezDepoTakip;

/// <summary>Arıza/bakım kayıtları ve zimmet iadesi.</summary>
public partial class Database
{
    public const int WarrantyWarningDays = 30;

    private static string Today => DateTime.Today.ToString("yyyy-MM-dd");

    /// <summary>Garantisi önümüzdeki 30 gün içinde bitecek mi?</summary>
    public static bool WarrantyEnding(object? value) =>
        DateTime.TryParse(value?.ToString(), out var end) &&
        end >= DateTime.Today && end <= DateTime.Today.AddDays(WarrantyWarningDays);

    public DataTable GetRepairs(long deviceId)
    {
        using var connection = Open();
        using var reader = Command(connection, """
            SELECT Id, FaultDate AS "Arıza Tarihi", Fault AS "Arıza", SentDate AS "Servise Gidiş",
                   ReturnDate AS "Bitiş", Work AS "Yapılan İşlem"
            FROM Repairs WHERE DeviceId=$d ORDER BY Id DESC
            """, ("$d", deviceId)).ExecuteReader();
        return ToTable(reader);
    }

    private static bool HasOpenRepair(SqliteConnection connection, long deviceId) =>
        (long)Command(connection, "SELECT COUNT(*) FROM Repairs WHERE DeviceId=$d AND ReturnDate IS NULL",
            ("$d", deviceId)).ExecuteScalar()! > 0;

    /// <summary>Yeni arıza açar ve cihazı "Arızalı" yapar. Açık kayıt varsa false döner.</summary>
    public bool OpenRepair(long deviceId, string fault)
    {
        var serialNo = (string)GetDevice(deviceId)["SerialNo"]!;
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        if (HasOpenRepair(connection, deviceId)) return false;
        Command(connection, "INSERT INTO Repairs (DeviceId, FaultDate, Fault) VALUES ($d, $t, $f)",
            ("$d", deviceId), ("$t", Today), ("$f", fault)).ExecuteNonQuery();
        Command(connection, "UPDATE Devices SET Status='Arızalı' WHERE Id=$d", ("$d", deviceId)).ExecuteNonQuery();
        Log(connection, serialNo, "Arıza kaydı", fault);
        transaction.Commit();
        return true;
    }

    /// <summary>Açık arızayı servise gönderildi olarak işaretler.</summary>
    public bool SendToService(long deviceId)
    {
        var serialNo = (string)GetDevice(deviceId)["SerialNo"]!;
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        int changed = Command(connection,
            "UPDATE Repairs SET SentDate=$t WHERE DeviceId=$d AND ReturnDate IS NULL AND SentDate IS NULL",
            ("$t", Today), ("$d", deviceId)).ExecuteNonQuery();
        if (changed == 0) return false;
        Log(connection, serialNo, "Servise gönderildi", null);
        transaction.Commit();
        return true;
    }

    /// <summary>Açık arızayı kapatır; cihaz personeldeyse "Zimmetli", değilse "Depoda" olur.</summary>
    public bool CloseRepair(long deviceId, string work)
    {
        var serialNo = (string)GetDevice(deviceId)["SerialNo"]!;
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        int changed = Command(connection,
            "UPDATE Repairs SET ReturnDate=$t, Work=$w WHERE DeviceId=$d AND ReturnDate IS NULL",
            ("$t", Today), ("$w", work), ("$d", deviceId)).ExecuteNonQuery();
        if (changed == 0) return false;
        Command(connection,
            "UPDATE Devices SET Status = CASE WHEN AssignedTo IS NULL THEN 'Depoda' ELSE 'Zimmetli' END WHERE Id=$d",
            ("$d", deviceId)).ExecuteNonQuery();
        Log(connection, serialNo, "Onarım bitti", work);
        transaction.Commit();
        return true;
    }

    /// <summary>Cihazı personelden geri alır. Arızalı veya hurda cihazın durumu değişmez.</summary>
    public void ReturnDevice(long deviceId)
    {
        var device = GetDevice(deviceId);
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        Command(connection,
            "UPDATE Devices SET AssignedTo=NULL, Status = CASE Status WHEN 'Zimmetli' THEN 'Depoda' ELSE Status END WHERE Id=$d",
            ("$d", deviceId)).ExecuteNonQuery();
        Log(connection, (string)device["SerialNo"]!, "İade alındı", $"Personel: {device["AssignedTo"]}");
        transaction.Commit();
    }
}
