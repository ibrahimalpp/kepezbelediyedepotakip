using Microsoft.Data.Sqlite;

namespace KepezDepoTakip;

/// <summary>Cihaz tipi ve müdürlük listelerini düzenler.</summary>
public class ListForm : Form
{
    private readonly Database _db;
    private readonly string _table;
    private readonly ListBox _list = new() { Dock = DockStyle.Fill };
    private readonly TextBox _name = new() { Width = 220 };

    public ListForm(Database db, string table, string title)
    {
        _db = db;
        _table = table;
        Text = title;
        Size = new Size(460, 450);
        StartPosition = FormStartPosition.CenterParent;

        var buttons = Ui.Bar(DockStyle.Bottom);
        var add = Ui.Button("Ekle", Add);
        buttons.Controls.AddRange(new Control[] { _name, add, Ui.Button("Seçileni Sil", Delete) });
        AcceptButton = add;
        Controls.AddRange(new Control[] { _list, buttons });
        Reload();
    }

    private void Reload()
    {
        _list.Items.Clear();
        _list.Items.AddRange(_db.GetItems(_table).ToArray<object>());
    }

    private void Add()
    {
        var name = _name.Text.Trim();
        if (name.Length == 0) return;
        try
        {
            _db.AddItem(_table, name);
            _name.Clear();
            Reload();
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            MessageBox.Show(this, "Bu kayıt zaten var.");
        }
    }

    private void Delete()
    {
        if (_list.SelectedItem is not Item item) return;
        if (MessageBox.Show(this, $"\"{item.Name}\" silinsin mi?", "Onay", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        try
        {
            _db.DeleteItem(_table, item.Id);
            Reload();
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            MessageBox.Show(this, "Bu kayıt bir cihazda kullanıldığı için silinemez.");
        }
    }
}
