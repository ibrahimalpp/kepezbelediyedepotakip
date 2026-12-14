namespace KepezDepoTakip;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        var path = Path.Combine(AppContext.BaseDirectory, "depo.sqlite");
        try
        {
            Database.Backup(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Microsoft.Data.Sqlite.SqliteException)
        {
            MessageBox.Show("Yedek alınamadı: " + ex.Message);
        }

        var db = new Database(path);
        using var login = new LoginForm(db);
        if (login.ShowDialog() != DialogResult.OK) return;
        db.CurrentUser = login.User!.Name;
        Application.Run(new MainForm(db, login.User));
    }
}
