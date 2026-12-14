using Microsoft.Data.Sqlite;

namespace KepezDepoTakip;

/// <summary>Cihaz ekleme ve güncelleme penceresi.</summary>
public class DeviceForm : Form
{
    private readonly Database _db;
    private readonly long? _id;
    private readonly Dictionary<string, TextBox> _texts = new();
    private readonly ComboBox _type = Ui.DropDown(320);
    private readonly ComboBox _department = Ui.DropDown(320);
    private readonly ComboBox _status = Ui.DropDown(320);
    private readonly DateTimePicker _warranty = new() { Width = 320, ShowCheckBox = true, Checked = false, Format = DateTimePickerFormat.Short };

    public DeviceForm(Database db, long? id)
    {
        _db = db;
        _id = id;
        Text = id is null ? "Yeni Cihaz Ekle" : "Cihaz Güncelle";
        Size = new Size(560, 700);
        StartPosition = FormStartPosition.CenterParent;

        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoScroll = true, Padding = new Padding(10) };
        void Row(string label, Control control)
        {
            table.Controls.Add(Ui.Caption(label));
            table.Controls.Add(control);
        }

        Row("Cihaz Tipi *", _type);
        Row("Durum", _status);
        Row("Müdürlük", _department);
        Row("Garanti Bitişi", _warranty);
        foreach (var (column, label) in Database.TextFields)
        {
            var box = new TextBox { Width = 320 };
            _texts[column] = box;
            Row(column == "SerialNo" ? label + " *" : label, box);
        }

        var buttons = Ui.Bar(DockStyle.Bottom);
        var save = Ui.Button("Kaydet", Save);
        buttons.Controls.Add(save);
        AcceptButton = save;
        Controls.AddRange(new Control[] { table, buttons });

        _type.Items.AddRange(db.GetItems("DeviceTypes").ToArray<object>());
        _department.Items.Add(new Item(0, "-"));
        _department.Items.AddRange(db.GetItems("Departments").ToArray<object>());
        _department.SelectedIndex = 0;
        _status.Items.AddRange(Database.Statuses);
        _status.SelectedIndex = 0;

        if (id is not null) LoadDevice(id.Value);
    }

    private void LoadDevice(long id)
    {
        var values = _db.GetDevice(id);
        foreach (var (column, box) in _texts)
            box.Text = values[column]?.ToString() ?? "";
        _status.SelectedItem = values["Status"];
        if (DateTime.TryParse(values["WarrantyEnd"]?.ToString(), out var warranty))
        {
            _warranty.Value = warranty;
            _warranty.Checked = true;
        }
        _type.SelectedItem = _type.Items.Cast<Item>().First(i => i.Id == (long)values["TypeId"]!);
        if (values["DepartmentId"] is long departmentId)
            _department.SelectedItem = _department.Items.Cast<Item>().First(i => i.Id == departmentId);
    }

    private void Save()
    {
        if (_type.SelectedItem is not Item type || _texts["SerialNo"].Text.Trim().Length == 0)
        {
            MessageBox.Show(this, "Cihaz tipi ve seri no zorunludur.");
            return;
        }

        var status = (string)_status.SelectedItem!;
        if (status == "Zimmetli" && _texts["AssignedTo"].Text.Trim().Length == 0)
        {
            MessageBox.Show(this, "Zimmetli cihaz için personel adı yazın.");
            return;
        }

        var values = _texts.ToDictionary(
            p => p.Key,
            p => (object?)(p.Value.Text.Trim() is { Length: > 0 } text ? text : null));
        values["TypeId"] = type.Id;
        values["DepartmentId"] = _department.SelectedItem is Item { Id: > 0 } department ? department.Id : null;
        values["Status"] = status;
        values["WarrantyEnd"] = _warranty.Checked ? _warranty.Value.ToString("yyyy-MM-dd") : null;

        try
        {
            _db.SaveDevice(_id, values);
            DialogResult = DialogResult.OK;
        }
        catch (SqliteException ex) when (ex.SqliteExtendedErrorCode == 2067) // UNIQUE
        {
            MessageBox.Show(this, "Bu seri numarası zaten kayıtlı.");
        }
        catch (SqliteException ex)
        {
            MessageBox.Show(this, "Kaydedilemedi: " + ex.Message);
        }
    }
}
