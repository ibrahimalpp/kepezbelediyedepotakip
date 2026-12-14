using System.Data;
using Microsoft.Data.Sqlite;

namespace KepezDepoTakip;

/// <summary>Toner, kablo gibi adetle takip edilen malzemeler.</summary>
public class SuppliesForm : Form
{
    private readonly Database _db;
    private readonly DataGridView _grid = Ui.Grid();
    private readonly TextBox _name = new() { Width = 200, PlaceholderText = "Yeni malzeme adı" };
    private readonly NumericUpDown _quantity = new() { Width = 80, Maximum = 100000 };
    private readonly NumericUpDown _critical = new() { Width = 80, Maximum = 100000, Value = 5 };
    private readonly NumericUpDown _amount = new() { Width = 80, Minimum = 1, Maximum = 100000 };
    private readonly TextBox _note = new() { Width = 240, PlaceholderText = "Kime / neden (isteğe bağlı)" };

    public SuppliesForm(Database db, User user)
    {
        _db = db;
        Text = "Sarf Malzeme Stoku";
        Size = new Size(850, 550);
        StartPosition = FormStartPosition.CenterParent;

        var add = Ui.Bar(DockStyle.Top);
        add.Controls.AddRange(new Control[]
        {
            _name, Ui.Caption("Adet"), _quantity, Ui.Caption("Kritik seviye"), _critical, Ui.Button("Malzeme Ekle", Add)
        });

        var move = Ui.Bar(DockStyle.Bottom);
        move.Controls.AddRange(new Control[]
        {
            Ui.Caption("Miktar"), _amount, _note,
            Ui.Button("Stok Girişi (+)", () => MoveStock(1)),
            Ui.Button("Stok Çıkışı (-)", () => MoveStock(-1))
        });
        if (user.IsAdmin) move.Controls.Add(Ui.Button("Malzeme Sil", Delete));

        Controls.AddRange(new Control[] { _grid, add, move });

        _grid.DataBindingComplete += (_, _) =>
        {
            if (_grid.Columns["Id"] is { } column) column.Visible = false;
            foreach (DataGridViewRow row in _grid.Rows)
                if (Convert.ToInt32(row.Cells["Adet"].Value) <= Convert.ToInt32(row.Cells["Kritik Seviye"].Value))
                    row.DefaultCellStyle.BackColor = Color.MistyRose;
        };
        Reload();
    }

    private void Reload() => _grid.DataSource = _db.GetSupplies();

    private (long Id, string Name)? Selected() =>
        _grid.CurrentRow is { } row ? (Convert.ToInt64(row.Cells["Id"].Value), Convert.ToString(row.Cells["Malzeme"].Value)!) : null;

    private void Add()
    {
        var name = _name.Text.Trim();
        if (name.Length == 0) return;
        try
        {
            _db.AddSupply(name, (int)_quantity.Value, (int)_critical.Value);
            _name.Clear();
            Reload();
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            MessageBox.Show(this, "Bu malzeme zaten kayıtlı.");
        }
    }

    private void MoveStock(int direction)
    {
        if (Selected() is not var (id, name)) return;
        if (!_db.MoveSupply(id, name, direction * (int)_amount.Value, _note.Text.Trim()))
        {
            MessageBox.Show(this, "Stokta bu kadar yok.");
            return;
        }
        _note.Clear();
        Reload();
    }

    private void Delete()
    {
        if (Selected() is not var (id, name)) return;
        if (MessageBox.Show(this, $"\"{name}\" silinsin mi?", "Onay", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        _db.DeleteSupply(id, name);
        Reload();
    }
}
