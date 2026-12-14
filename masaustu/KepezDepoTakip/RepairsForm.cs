namespace KepezDepoTakip;

/// <summary>Seçili cihazın arıza ve bakım geçmişi.</summary>
public class RepairsForm : Form
{
    private readonly Database _db;
    private readonly long _deviceId;
    private readonly DataGridView _grid = Ui.Grid();
    private readonly TextBox _text = new() { Width = 340, PlaceholderText = "Arıza veya yapılan işlem" };

    public RepairsForm(Database db, long deviceId, string serialNo)
    {
        _db = db;
        _deviceId = deviceId;
        Text = $"Arıza ve Bakım - {serialNo}";
        Size = new Size(900, 500);
        StartPosition = FormStartPosition.CenterParent;

        var bar = Ui.Bar(DockStyle.Bottom);
        bar.Controls.AddRange(new Control[]
        {
            _text,
            Ui.Button("Arıza Aç", OpenRepair),
            Ui.Button("Servise Gönder", Send),
            Ui.Button("Onarım Bitti", CloseRepair)
        });
        Controls.AddRange(new Control[] { _grid, bar });
        _grid.DataBindingComplete += (_, _) => { if (_grid.Columns["Id"] is { } column) column.Visible = false; };
        Reload();
    }

    private void Reload() => _grid.DataSource = _db.GetRepairs(_deviceId);

    private bool HasText()
    {
        if (_text.Text.Trim().Length > 0) return true;
        MessageBox.Show(this, "Önce açıklama kutusunu doldurun.");
        return false;
    }

    private void OpenRepair()
    {
        if (!HasText()) return;
        Finish(_db.OpenRepair(_deviceId, _text.Text.Trim()), "Bu cihazın zaten açık bir arıza kaydı var.");
    }

    private void Send() =>
        Finish(_db.SendToService(_deviceId), "Servise gönderilecek açık arıza kaydı yok.");

    private void CloseRepair()
    {
        if (!HasText()) return;
        Finish(_db.CloseRepair(_deviceId, _text.Text.Trim()), "Açık arıza kaydı yok.");
    }

    private void Finish(bool done, string failure)
    {
        if (!done)
        {
            MessageBox.Show(this, failure);
            return;
        }
        _text.Clear();
        Reload();
    }
}
