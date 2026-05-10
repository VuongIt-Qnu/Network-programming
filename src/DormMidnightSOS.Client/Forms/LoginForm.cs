using System.Drawing;
using System.Windows.Forms;
using DormMidnightSOS.Common.Enums;

namespace DormMidnightSOS.Client.Forms;

/// <summary>
/// Form đăng nhập đầu vào: chọn vai trò (Sinh viên/Bảo vệ),
/// nhập MSSV, tên, phòng, host server.
/// </summary>
public class LoginForm : Form
{
    private readonly TextBox _txtSid = new();
    private readonly TextBox _txtName = new();
    private readonly TextBox _txtRoom = new();
    private readonly TextBox _txtHost = new();
    private readonly ComboBox _cbRole = new();

    public string StudentId => _txtSid.Text.Trim();
    public string DisplayName => _txtName.Text.Trim();
    public string Room => _txtRoom.Text.Trim().ToUpper();
    public string Host => string.IsNullOrEmpty(_txtHost.Text.Trim()) ? "127.0.0.1" : _txtHost.Text.Trim();
    public UserRole Role { get; private set; } = UserRole.Student;

    public LoginForm()
    {
        Text = "Dorm Midnight SOS — Đăng nhập";
        Size = new Size(520, 460);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = ColorTranslator.FromHtml("#1E1E2E");
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10);

        var lblTitle = new Label
        {
            Text = "🏢 SOS KÝ TÚC XÁ",
            Font = new Font("Segoe UI", 18, FontStyle.Bold),
            ForeColor = ColorTranslator.FromHtml("#2A9D8F"),
            Location = new Point(20, 20),
            AutoSize = true
        };
        Controls.Add(lblTitle);

        int y = 80;
        AddField("MSSV / ID:", _txtSid, ref y, "225101001");
        AddField("Tên hiển thị:", _txtName, ref y, "Vương");
        AddField("Phòng:", _txtRoom, ref y, "A101");

        Controls.Add(new Label { Text = "Vai trò:", Location = new Point(20, y + 4), AutoSize = true, ForeColor = Color.White });
        _cbRole.Location = new Point(160, y);
        _cbRole.Size = new Size(320, 30);
        _cbRole.DropDownStyle = ComboBoxStyle.DropDownList;
        _cbRole.Items.AddRange(new object[] { "Sinh viên (Student)", "Bảo vệ (Security)" });
        _cbRole.SelectedIndex = 0;
        _cbRole.BackColor = ColorTranslator.FromHtml("#161625");
        _cbRole.ForeColor = Color.White;
        Controls.Add(_cbRole);
        y += 50;

        AddField("Server host:", _txtHost, ref y, "127.0.0.1");

        var btnOk = new Button
        {
            Text = "🔌 KẾT NỐI",
            Location = new Point(20, y + 30),
            Size = new Size(460, 50),
            BackColor = ColorTranslator.FromHtml("#2A9D8F"),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 12, FontStyle.Bold),
            DialogResult = DialogResult.OK
        };
        btnOk.Click += (_, _) =>
        {
            Role = _cbRole.SelectedIndex == 1 ? UserRole.Security : UserRole.Student;
            if (string.IsNullOrWhiteSpace(StudentId) || string.IsNullOrWhiteSpace(Room))
            {
                MessageBox.Show("Vui lòng nhập MSSV và Phòng.", "Thiếu thông tin",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                DialogResult = DialogResult.None;
            }
        };
        Controls.Add(btnOk);
        AcceptButton = btnOk;
    }

    private void AddField(string label, TextBox tb, ref int y, string ph)
    {
        Controls.Add(new Label { Text = label, Location = new Point(20, y + 4), AutoSize = true, ForeColor = Color.White });
        tb.Location = new Point(160, y);
        tb.Size = new Size(320, 30);
        tb.PlaceholderText = ph;
        tb.BackColor = ColorTranslator.FromHtml("#161625");
        tb.ForeColor = Color.White;
        Controls.Add(tb);
        y += 50;
    }
}
