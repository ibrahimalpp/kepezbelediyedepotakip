using System.Data;
using System.Globalization;
using System.Text;

namespace KepezDepoTakip;

public class MainForm : Form
{
    private const string All = "Tümü";
    private static readonly CompareInfo Turkish = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;

    private readonly Database _db;
    private readonly User _user;
    private readonly DataGridView _grid = Ui.Grid();
    private readonly TextBox _search = new() { Width = 260, PlaceholderText = "Ara: seri no, marka, personel..." };
    private readonly ComboBox _status = Ui.DropDown(140);
    private readonly ComboBox _department = Ui.DropDown(240);
    private readonly ToolStripStatusLabel _summary = new();
    private DataTable _devices = new();

    public MainForm(Database db, User user)
    {
        _db = db;
        _user = user;
        Text = $"Antalya Kepez Belediyesi - Depo Takip - {user.Name} ({user.Role})";
        Size = new Size(1200, 700);
        StartPosition = FormStartPosition.CenterScreen;

        var filters = Ui.Bar(DockStyle.Top);
        filters.Controls.AddRange(new Control[] { _search, Ui.Caption("Durum"), _status, Ui.Caption("Müdürlük"), _department });

        var buttons = Ui.Bar(DockStyle.Bottom);
        buttons.Controls.AddRange(new Control[]
        {
            Ui.Button("Cihaz Ekle", () => Edit(null)),
            Ui.Button("Cihaz Güncelle", () => { if (SelectedId() is long id) Edit(id); }),
            Ui.Button("Zimmet Tutanağı", PrintHandover),
            Ui.Button("Zimmet İade", ReturnDevice),
            Ui.Button("Arıza / Bakım", ShowRepairs),
            Ui.Button("Özet", ShowDashboard),
            Ui.Button("Sarf Stok", ShowSupplies),
            Ui.Button("Hareket Geçmişi", ShowHistory),
            Ui.Button("Excel'e Aktar", Export)
        });
        if (user.IsAdmin)
            buttons.Controls.AddRange(new Control[]
            {
                Ui.Button("Cihaz Sil", Delete),
                Ui.Button("Cihaz Tipleri", () => EditList("DeviceTypes", "Cihaz Tipleri")),
                Ui.Button("Müdürlükler", () => EditList("Departments", "Müdürlükler")),
                Ui.Button("Kullanıcılar", ShowUsers)
            });

        var statusStrip = new StatusStrip();
        statusStrip.Items.Add(_summary);

        Controls.AddRange(new Control[] { _grid, filters, buttons, statusStrip });

        _status.Items.Add(All);
        _status.Items.AddRange(Database.Statuses);
        _status.SelectedIndex = 0;
        LoadDepartments();

        _grid.DataBindingComplete += (_, _) => { if (_grid.Columns["Id"] is { } column) column.Visible = false; };
        _search.TextChanged += (_, _) => ApplyFilter();
        _status.SelectedIndexChanged += (_, _) => ApplyFilter();
        _department.SelectedIndexChanged += (_, _) => ApplyFilter();
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0 && SelectedId() is long id) Edit(id); };

        Reload();
        Shown += (_, _) => ShowDashboard();
    }

    private void LoadDepartments()
    {
        var selected = _department.SelectedItem as string;
        _department.Items.Clear();
        _department.Items.Add(All);
        _department.Items.AddRange(_db.GetItems("Departments").Select(d => d.Name).ToArray<object>());
        _department.SelectedIndex = Math.Max(0, _department.Items.IndexOf(selected ?? All));
    }

    private void Reload()
    {
        _devices = _db.GetDevices();
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var text = _search.Text.Trim();
        var status = _status.SelectedItem as string ?? All;
        var department = _department.SelectedItem as string ?? All;

        var view = _devices.Clone();
        foreach (DataRow row in _devices.Rows)
        {
            if (status != All && row["Durum"].ToString() != status) continue;
            if (department != All && row["Müdürlük"].ToString() != department) continue;
            if (text.Length > 0 && !row.ItemArray.Skip(1).Any(v =>
                    Turkish.IndexOf(v?.ToString() ?? "", text, CompareOptions.IgnoreCase) >= 0)) continue;
            view.ImportRow(row);
        }

        _grid.DataSource = view;
        var counts = Database.Statuses.Select(s => $"{s}: {view.Select($"Durum = '{s}'").Length}");
        _summary.Text = $"Listelenen: {view.Rows.Count} / {_devices.Rows.Count}    " + string.Join("    ", counts) + $"    Azalan sarf: {_db.LowSupplyCount()}";
    }

    private long? SelectedId() =>
        _grid.CurrentRow is { } row ? Convert.ToInt64(row.Cells["Id"].Value) : null;

    private void Edit(long? id)
    {
        using var form = new DeviceForm(_db, id);
        if (form.ShowDialog(this) == DialogResult.OK) Reload();
    }

    private void Delete()
    {
        if (SelectedId() is not long id) return;
        if (MessageBox.Show(this, "Seçili cihaz silinsin mi?", "Onay", MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        _db.DeleteDevice(id);
        Reload();
    }

    private void EditList(string table, string title)
    {
        using var form = new ListForm(_db, table, title);
        form.ShowDialog(this);
        LoadDepartments();
        Reload();
    }

    private void PrintHandover()
    {
        if (_grid.CurrentRow?.DataBoundItem is not DataRowView view) return;
        if (view.Row["Durum"].ToString() != "Zimmetli")
        {
            MessageBox.Show(this, "Tutanak için cihazın durumu \"Zimmetli\" olmalı.");
            return;
        }
        try
        {
            HandoverReport.Open(view.Row, _user.Name, isReturn: false);
        }
        catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception)
        {
            MessageBox.Show(this, "Tutanak açılamadı: " + ex.Message);
        }
    }

    private void ReturnDevice()
    {
        if (_grid.CurrentRow?.DataBoundItem is not DataRowView view) return;
        var person = view.Row["Zimmetli Personel"].ToString();
        if (string.IsNullOrEmpty(person))
        {
            MessageBox.Show(this, "Bu cihaz kimseye zimmetli değil.");
            return;
        }
        if (MessageBox.Show(this, $"Cihaz {person} adlı kişiden iade alınsın mı?", "Onay",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

        _db.ReturnDevice(Convert.ToInt64(view.Row["Id"]));
        // Satır, iade öncesi bilgileri tuttuğu için tutanakta personel adı yer alır.
        try
        {
            HandoverReport.Open(view.Row, _user.Name, isReturn: true);
        }
        catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception)
        {
            MessageBox.Show(this, "İade kaydedildi ama tutanak açılamadı: " + ex.Message);
        }
        Reload();
    }

    private void ShowRepairs()
    {
        if (_grid.CurrentRow?.DataBoundItem is not DataRowView view) return;
        using var form = new RepairsForm(_db, Convert.ToInt64(view.Row["Id"]), view.Row["Seri No"].ToString()!);
        form.ShowDialog(this);
        Reload();
    }

    private void ShowDashboard()
    {
        using var form = new DashboardForm(_db);
        form.ShowDialog(this);
    }

    private void ShowSupplies()
    {
        using var form = new SuppliesForm(_db, _user);
        form.ShowDialog(this);
        ApplyFilter();
    }

    private void ShowUsers()
    {
        using var form = new UsersForm(_db, _user);
        form.ShowDialog(this);
    }

    private void ShowHistory()
    {
        using var form = new Form { Text = "Hareket Geçmişi", Size = new Size(800, 500), StartPosition = FormStartPosition.CenterParent };
        var grid = Ui.Grid();
        grid.DataSource = _db.GetHistory();
        form.Controls.Add(grid);
        form.ShowDialog(this);
    }

    private void Export()
    {
        using var dialog = new SaveFileDialog { Filter = "CSV (Excel)|*.csv", FileName = $"depo-{DateTime.Now:yyyy-MM-dd}.csv" };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var view = (DataTable)_grid.DataSource!;
            var columns = view.Columns.Cast<DataColumn>().Where(c => c.ColumnName != "Id").ToList();
            var lines = new List<string> { string.Join(";", columns.Select(c => Csv(c.ColumnName))) };
            lines.AddRange(view.Rows.Cast<DataRow>().Select(r => string.Join(";", columns.Select(c => Csv(r[c].ToString() ?? "")))));
            File.WriteAllLines(dialog.FileName, lines, new UTF8Encoding(true));
        }
        catch (IOException ex)
        {
            MessageBox.Show(this, "Dosya yazılamadı: " + ex.Message);
        }
    }

    private static string Csv(string value)
    {
        // Excel'in hücreyi formül olarak çalıştırmasını engelle.
        if (value.Length > 0 && "=+-@".Contains(value[0])) value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
