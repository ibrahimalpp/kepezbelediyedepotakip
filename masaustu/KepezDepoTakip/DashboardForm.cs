using System.Data;

namespace KepezDepoTakip;

/// <summary>Özet ekranı: sayılar ve müdürlüklere göre cihaz grafiği.</summary>
public class DashboardForm : Form
{
    public DashboardForm(Database db)
    {
        Text = "Özet";
        Size = new Size(900, 600);
        StartPosition = FormStartPosition.CenterParent;
        KeyPreview = true;
        KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) Close(); };

        var devices = db.GetDevices();
        var rows = devices.Rows.Cast<DataRow>().ToList();
        int Count(string status) => rows.Count(r => r["Durum"].ToString() == status);

        var cards = Ui.Bar(DockStyle.Top);
        foreach (var (title, value, color) in new[]
        {
            ("Toplam Cihaz", rows.Count, Color.SteelBlue),
            ("Depoda", Count("Depoda"), Color.SeaGreen),
            ("Zimmetli", Count("Zimmetli"), Color.SlateBlue),
            ("Arızalı", Count("Arızalı"), Color.Firebrick),
            ("Azalan Sarf", db.LowSupplyCount(), Color.DarkOrange),
            ("Garantisi Bitiyor", rows.Count(r => Database.WarrantyEnding(r["Garanti Bitişi"])), Color.Goldenrod)
        })
        {
            cards.Controls.Add(new Label
            {
                Text = $"{value}\n{title}",
                Size = new Size(130, 80),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font(Font.FontFamily, 12, FontStyle.Bold),
                BackColor = color,
                ForeColor = Color.White,
                Margin = new Padding(4)
            });
        }

        var groups = rows
            .GroupBy(r => r["Müdürlük"] is DBNull ? "Belirtilmemiş" : r["Müdürlük"].ToString()!)
            .Select(g => (Name: g.Key, Count: g.Count()))
            .OrderByDescending(g => g.Count)
            .ToList();

        var chart = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.White };
        chart.AutoScrollMinSize = new Size(0, 50 + groups.Count * 34);
        chart.Resize += (_, _) => chart.Invalidate();
        chart.Scroll += (_, _) => chart.Invalidate();
        chart.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.TranslateTransform(0, chart.AutoScrollPosition.Y);
            using var bold = new Font(Font, FontStyle.Bold);
            g.DrawString("Müdürlüklere göre cihaz sayısı", bold, Brushes.Black, 12, 12);
            if (groups.Count == 0)
            {
                g.DrawString("Henüz cihaz yok.", Font, Brushes.Gray, 12, 44);
                return;
            }

            const int labelWidth = 260;
            int maxBar = Math.Max(50, chart.ClientSize.Width - labelWidth - 70);
            int max = groups[0].Count;
            int y = 44;
            foreach (var (name, count) in groups)
            {
                g.DrawString(name, Font, Brushes.Black, new RectangleF(12, y + 3, labelWidth - 16, 22));
                int width = maxBar * count / max;
                g.FillRectangle(Brushes.SteelBlue, labelWidth, y, width, 24);
                g.DrawString(count.ToString(), Font, Brushes.Black, labelWidth + width + 8, y + 3);
                y += 34;
            }
        };

        Controls.AddRange(new Control[] { chart, cards });
    }
}
