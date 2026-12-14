using Microsoft.Data.Sqlite;

namespace KepezDepoTakip;

/// <summary>Kullanıcı yönetimi (yalnızca yönetici açabilir).</summary>
public class UsersForm : Form
{
    private readonly Database _db;
    private readonly User _current;
    private readonly ListBox _list = new() { Dock = DockStyle.Fill, DisplayMember = "Label" };
    private readonly TextBox _name = new() { Width = 150, PlaceholderText = "Kullanıcı adı" };
    private readonly TextBox _password = new() { Width = 150, PlaceholderText = "Şifre", UseSystemPasswordChar = true };
    private readonly ComboBox _role = Ui.DropDown(110);

    private record Row(User User)
    {
        public string Label => $"{User.Name}  ({User.Role})";
    }

    public UsersForm(Database db, User current)
    {
        _db = db;
        _current = current;
        Text = "Kullanıcılar";
        Size = new Size(620, 450);
        StartPosition = FormStartPosition.CenterParent;

        _role.Items.AddRange(new object[] { User.Staff, User.Admin });
        _role.SelectedIndex = 0;

        var buttons = Ui.Bar(DockStyle.Bottom);
        buttons.Controls.AddRange(new Control[]
        {
            _name, _password, _role,
            Ui.Button("Ekle", Add),
            Ui.Button("Şifre Sıfırla", ResetPassword),
            Ui.Button("Seçileni Sil", Delete)
        });
        Controls.AddRange(new Control[] { _list, buttons });
        Reload();
    }

    private void Reload()
    {
        _list.Items.Clear();
        _list.Items.AddRange(_db.GetUsers().Select(u => (object)new Row(u)).ToArray());
    }

    private void Add()
    {
        var name = _name.Text.Trim();
        if (name.Length == 0 || _password.Text.Length < 6)
        {
            MessageBox.Show(this, "Kullanıcı adı yazın; şifre en az 6 karakter olsun.");
            return;
        }
        try
        {
            _db.AddUser(name, _password.Text, (string)_role.SelectedItem!);
            _name.Clear();
            _password.Clear();
            Reload();
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            MessageBox.Show(this, "Bu kullanıcı adı zaten var.");
        }
    }

    private void ResetPassword()
    {
        if (_list.SelectedItem is not Row row) return;
        if (_password.Text.Length < 6)
        {
            MessageBox.Show(this, "Yeni şifreyi şifre kutusuna yazın (en az 6 karakter).");
            return;
        }
        _db.SetPassword(row.User.Id, _password.Text);
        _password.Clear();
        MessageBox.Show(this, "Şifre değiştirildi.");
    }

    private void Delete()
    {
        if (_list.SelectedItem is not Row row) return;
        // Kendini silemediği için en az bir yönetici her zaman kalır.
        if (row.User.Id == _current.Id)
        {
            MessageBox.Show(this, "Kendi hesabınızı silemezsiniz.");
            return;
        }
        if (MessageBox.Show(this, $"\"{row.User.Name}\" silinsin mi?", "Onay", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        _db.DeleteUser(row.User.Id);
        Reload();
    }
}
