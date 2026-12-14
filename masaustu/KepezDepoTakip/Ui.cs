namespace KepezDepoTakip;

/// <summary>Pencerelerde ortak kullanılan kontroller.</summary>
internal static class Ui
{
    public static Button Button(string text, Action onClick)
    {
        var button = new Button { Text = text, AutoSize = true, MinimumSize = new Size(110, 32) };
        button.Click += (_, _) => onClick();
        return button;
    }

    public static Label Caption(string text) =>
        new() { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(8, 7, 4, 0) };

    public static ComboBox DropDown(int width) =>
        new() { Width = width, DropDownStyle = ComboBoxStyle.DropDownList };

    public static FlowLayoutPanel Bar(DockStyle dock) =>
        new() { Dock = dock, AutoSize = true, Padding = new Padding(8) };

    public static DataGridView Grid() => new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        MultiSelect = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.DisplayedCells,
        BackgroundColor = SystemColors.Window
    };
}
