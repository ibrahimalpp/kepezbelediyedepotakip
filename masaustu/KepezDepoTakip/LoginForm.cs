namespace KepezDepoTakip;

/// <summary>Giriş penceresi. Hiç kullanıcı yoksa ilk yönetici hesabını oluşturur.</summary>
public class LoginForm : Form
{
    private readonly Database _db;
    private readonly bool _firstRun;
    private readonly TextBox _name = new() { Width = 220 };
    private readonly TextBox _password = new() { Width = 220, UseSystemPasswordChar = true };
    private readonly TextBox _repeat = new() { Width = 220, UseSystemPasswordChar = true };

    public User? User { get; private set; }

    public LoginForm(Database db)
    {
        _db = db;
        _firstRun = !db.HasUsers();
        Text = _firstRun ? "Yönetici Hesabı Oluştur" : "Depo Takip - Giriş";
        Size = new Size(440, _firstRun ? 250 : 210);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;

        var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(10) };
        table.Controls.AddRange(new Control[] { Ui.Caption("Kullanıcı Adı"), _name, Ui.Caption("Şifre"), _password });
        if (_firstRun) table.Controls.AddRange(new Control[] { Ui.Caption("Şifre (tekrar)"), _repeat });

        var buttons = Ui.Bar(DockStyle.Bottom);
        var ok = Ui.Button(_firstRun ? "Oluştur" : "Giriş Yap", Submit);
        buttons.Controls.Add(ok);
        AcceptButton = ok;
        Controls.AddRange(new Control[] { table, buttons });
    }

    private void Submit()
    {
        var name = _name.Text.Trim();
        if (_firstRun)
        {
            if (name.Length == 0 || _password.Text.Length < 6)
            {
                MessageBox.Show(this, "Kullanıcı adı yazın; şifre en az 6 karakter olsun.");
                return;
            }
            if (_password.Text != _repeat.Text)
            {
                MessageBox.Show(this, "Şifreler aynı değil.");
                return;
            }
            _db.AddUser(name, _password.Text, KepezDepoTakip.User.Admin);
        }

        User = _db.Login(name, _password.Text);
        if (User is null)
        {
            MessageBox.Show(this, "Kullanıcı adı veya şifre yanlış.");
            _password.Clear();
            return;
        }
        DialogResult = DialogResult.OK;
    }
}
