using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Media;
using DormMidnightSOS.Common.Models;
using DormMidnightSOS.Common.Enums;
using DormMidnightSOS.Client.Services;

namespace DormMidnightSOS.Client.Forms;

public partial class StudentClientForm : Form
{
    private readonly TcpClientService _clientService;
    private string _roomNumber = "A101";
    private SoundPlayer? _emergencySound;

    // Lưu yêu cầu gần nhất để hỗ trợ hủy
    private SOSRequest? _lastRequest = null;
    private System.Windows.Forms.Timer? _cancelTimer = null;   // Đếm ngược 30 giây cho nút hủy

    // UI Controls
    private Button btnMedical = null!;
    private Button btnFacility = null!;
    private Button btnFood = null!;
    private Button btnCancel = null!;           // ← Nút Hủy mới thêm
    private Label lblStatus = null!;
    private Label lblTitle = null!;

    public StudentClientForm()
    {
        InitializeComponent();
        SetupUI();

        _clientService = new TcpClientService();
        _emergencySound = new SoundPlayer();

        _clientService.OnBroadcastReceived += OnBroadcastMessageReceived;
        _clientService.OnConnectionStatusChanged += OnConnectionStatusChanged;

        _ = StartInitialFlow();
    }

    private void InitializeComponent()
    {
        this.SuspendLayout();
        this.Text = "Dorm Midnight SOS - Sinh Viên";
        this.Size = new Size(950, 750);           // Tăng nhẹ kích thước
        this.BackColor = ColorTranslator.FromHtml("#1E1E2E"); // Main Background requested
        this.FormBorderStyle = FormBorderStyle.FixedSingle;
        this.StartPosition = FormStartPosition.CenterScreen;
        this.MaximizeBox = false;

        lblTitle = new Label();
        lblStatus = new Label();
        btnMedical = new Button();
        btnFacility = new Button();
        btnFood = new Button();
        btnCancel = new Button();

        this.ResumeLayout(false);
    }

    private void SetupUI()
    {
        this.SuspendLayout();

        // Title
        lblTitle.Text = "HỆ THỐNG CỨU TRỢ KTX ĐÊM";
        lblTitle.Font = new Font("Segoe UI", 24, FontStyle.Bold);
        lblTitle.ForeColor = Color.White;
        lblTitle.Location = new Point(0, 30);
        lblTitle.Size = new Size(950, 60);
        lblTitle.TextAlign = ContentAlignment.MiddleCenter;
        this.Controls.Add(lblTitle);

        // 3 nút lớn với màu sắc mới được yêu cầu
        btnMedical = CreateBigButton("🚑 CẤP CỨU Y TẾ", ColorTranslator.FromHtml("#E63939"), 0);
        btnFacility = CreateBigButton("🔧 BÁO HỎNG", ColorTranslator.FromHtml("#F77F00"), 1);
        btnFood = CreateBigButton("🍜 XIN ĐỒ ĂN", ColorTranslator.FromHtml("#2A9D8F"), 2);

        btnMedical.Click += (s, e) => SendRequestAsync(RequestType.MedicalEmergency);
        btnFacility.Click += (s, e) => SendRequestAsync(RequestType.FacilityIssue);
        btnFood.Click += (s, e) => SendRequestAsync(RequestType.FoodRequest);

        // Nút Hủy yêu cầu
        btnCancel = new Button
        {
            Text = "❌ HỦY YÊU CẦU GẦN NHẤT",
            Size = new Size(830, 70),
            Location = new Point(60, 540),
            Font = new Font("Segoe UI Semibold", 15, FontStyle.Bold),
            BackColor = Color.FromArgb(60, 60, 70),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Visible = false,
            Cursor = Cursors.Hand,
            FlatAppearance = { BorderSize = 0 }
        };
        btnCancel.Click += BtnCancel_Click;
        this.Controls.Add(btnCancel);

        // Status label
        lblStatus.Text = "Đang khởi động...";
        lblStatus.Font = new Font("Segoe UI", 13, FontStyle.Italic);
        lblStatus.ForeColor = Color.FromArgb(180, 180, 190);
        lblStatus.Location = new Point(60, 630);
        lblStatus.Size = new Size(830, 45);
        lblStatus.TextAlign = ContentAlignment.MiddleLeft;
        this.Controls.Add(lblStatus);

        this.ResumeLayout(true);
    }

    private Button CreateBigButton(string text, Color color, int index)
    {
        var btn = new Button
        {
            Text = text,
            Size = new Size(830, 130),
            Location = new Point(60, 110 + index * 145),
            Font = new Font("Segoe UI", 22, FontStyle.Bold),
            BackColor = color,
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            FlatAppearance = { BorderSize = 0 }
        };
        this.Controls.Add(btn);
        return btn;
    }

    private async Task StartInitialFlow()
    {
        await Task.Delay(500);
        string input = Microsoft.VisualBasic.Interaction.InputBox(
            "Chào mừng bạn đến với hệ thống SOS KTX.\nVui lòng nhập số phòng của bạn:", 
            "Thông tin phòng", "A101", -1, -1);
        
        if (string.IsNullOrWhiteSpace(input))
        {
            Application.Exit();
            return;
        }

        _roomNumber = input.Trim().ToUpper();
        await ConnectToServer();
    }

    private async Task ConnectToServer()
    {
        lblStatus.Text = $"Đang kết nối với Server (Phòng {_roomNumber})...";
        lblStatus.ForeColor = Color.Orange;

        bool connected = await _clientService.ConnectAsync(_roomNumber);

        if (connected)
        {
            lblStatus.Text = $"✅ Đã kết nối hệ thống - Phòng {_roomNumber}";
            lblStatus.ForeColor = Color.Lime;
        }
        else
        {
            lblStatus.Text = "❌ Lỗi kết nối. Vui lòng kiểm tra lại Server.";
            lblStatus.ForeColor = Color.Red;
        }
    }

    private async void SendRequestAsync(RequestType type)
    {
        var request = new SOSRequest(_roomNumber, type, 
            $"Yêu cầu từ phòng {_roomNumber} lúc {DateTime.Now:HH:mm}");

        _lastRequest = request;                    // Lưu lại để có thể hủy
        btnCancel.Visible = true;                  // Hiện nút hủy

        // Bắt đầu đếm ngược 30 giây cho nút hủy
        StartCancelTimer();

        lblStatus.Text = "Đang gửi yêu cầu...";
        bool sent = await _clientService.SendSOSAsync(request);

        if (sent)
        {
            lblStatus.Text = $"✅ Gửi thành công: {type.GetDisplayName()}";
            MessageBox.Show("✅ Yêu cầu của bạn đã được gửi thành công!\n\nBạn có thể hủy yêu cầu trong 30 giây nếu bấm nhầm.", 
                "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        else
        {
            lblStatus.Text = "❌ Gửi thất bại. Server hiện không phản hồi.";
            btnCancel.Visible = false;
            _lastRequest = null;
            MessageBox.Show("❌ Không gửi được yêu cầu. Vui lòng kiểm tra kết nối.", 
                "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // ==================== NÚT HỦY YÊU CẦU ====================
    private async void BtnCancel_Click(object? sender, EventArgs e)
    {
        if (_lastRequest == null) return;

        _lastRequest.IsCanceled = true;
        _lastRequest.Status = RequestStatus.Canceled;

        bool canceled = await _clientService.SendSOSAsync(_lastRequest);

        if (canceled)
        {
            MessageBox.Show("✅ Yêu cầu đã được hủy thành công.", 
                "Hủy yêu cầu", MessageBoxButtons.OK, MessageBoxIcon.Information);
            
            lblStatus.Text = "Yêu cầu gần nhất đã được hủy.";
        }
        else
        {
            MessageBox.Show("❌ Không thể hủy yêu cầu. Server không phản hồi.", 
                "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        btnCancel.Visible = false;
        _lastRequest = null;
        StopCancelTimer();
    }

    // Đếm ngược 30 giây cho nút hủy
    private void StartCancelTimer()
    {
        StopCancelTimer();
        _cancelTimer = new System.Windows.Forms.Timer { Interval = 30000 }; // 30 giây
        _cancelTimer.Tick += (s, e) =>
        {
            btnCancel.Visible = false;
            _lastRequest = null;
            StopCancelTimer();
        };
        _cancelTimer.Start();
    }

    private void StopCancelTimer()
    {
        _cancelTimer?.Stop();
        _cancelTimer?.Dispose();
        _cancelTimer = null;
    }

    // ==================== NHẬN THÔNG BÁO TỪ SERVER ====================
    private void OnBroadcastMessageReceived(BroadcastMessage msg)
    {
        if (this.InvokeRequired)
        {
            this.Invoke(new Action(() => OnBroadcastMessageReceived(msg)));
            return;
        }

        using var broadcastForm = new Form
        {
            Text = msg.Title,
            Size = new Size(650, 400),
            StartPosition = FormStartPosition.CenterScreen,
            FormBorderStyle = FormBorderStyle.None, // Loại bỏ viền mặc định để tùy chỉnh
            BackColor = msg.Priority >= 2 ? Color.FromArgb(139, 0, 0) : Color.FromArgb(255, 140, 0),
            ForeColor = Color.White,
            TopMost = true,
            Padding = new Padding(2) // Tạo khoảng cách cho viền
        };

        // Panel viền (Light Yellow cho thông báo quan trọng)
        var pnlBorder = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = msg.Priority >= 2 ? ColorTranslator.FromHtml("#FFFACD") : Color.Transparent, // LemonChiffon (Light Yellow)
            Padding = new Padding(3) 
        };
        broadcastForm.Controls.Add(pnlBorder);

        var pnlContent = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = msg.Priority >= 2 ? Color.FromArgb(100, 0, 0) : Color.FromArgb(200, 100, 0)
        };
        pnlBorder.Controls.Add(pnlContent);

        var lblTitle = new Label
        {
            Text = "🚨 " + msg.Title,
            Font = new Font("Segoe UI", 20, FontStyle.Bold),
            ForeColor = Color.White,
            Location = new Point(0, 30),
            Size = new Size(640, 60),
            TextAlign = ContentAlignment.MiddleCenter
        };

        var lblContent = new Label
        {
            Text = msg.Content,
            Font = new Font("Segoe UI", 12, FontStyle.Regular),
            ForeColor = Color.WhiteSmoke,
            Location = new Point(40, 110),
            Size = new Size(560, 150),
            TextAlign = ContentAlignment.MiddleCenter
        };

        var btnOK = new Button
        {
            Text = "ĐÃ HIỂU",
            Location = new Point(225, 290),
            Size = new Size(200, 60),
            Font = new Font("Segoe UI", 14, FontStyle.Bold),
            BackColor = Color.White,
            ForeColor = Color.Black,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand
        };
        btnOK.Click += (s, e) => broadcastForm.Close();

        pnlContent.Controls.Add(lblTitle);
        pnlContent.Controls.Add(lblContent);
        pnlContent.Controls.Add(btnOK);

        if (msg.Priority >= 2)
        {
            try
            {
                _emergencySound?.Play();
                System.Media.SystemSounds.Hand.Play();
            }
            catch { }
        }

        broadcastForm.ShowDialog();
    }

    private void OnConnectionStatusChanged(string status)
    {
        if (this.InvokeRequired)
        {
            this.Invoke(new Action(() => OnConnectionStatusChanged(status)));
            return;
        }

        lblStatus.Text = status;
        lblStatus.ForeColor = status.Contains("Đã kết nối") ? Color.Lime : Color.Red;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        StopCancelTimer();
        _clientService.Dispose();
        base.OnFormClosing(e);
    }
}