using System.Drawing;
using System.Windows.Forms;
using DormMidnightSOS.Common.Models;
using DormMidnightSOS.Common.Enums;

namespace DormMidnightSOS.Server.Controls;

/// <summary>
/// UserControl hiển thị một yêu cầu SOS đẹp và rõ ràng
/// </summary>
public partial class RequestItemControl : UserControl
{
    private SOSRequest _request = null!;

    // Các control con
    private Label? lblRoom;
    private Label? lblType;
    private Label? lblTime;
    private Label? lblDescription;
    private Button? btnMarkDone;
    private Panel? pnlStatus;

    public event Action<SOSRequest>? OnMarkAsDone;

    public RequestItemControl()
    {
        InitializeComponent();
        SetupAppearance();
    }

    public void SetRequest(SOSRequest request)
    {
        _request = request;
        UpdateUI();
    }

    private void SetupAppearance()
    {
        this.Size = new Size(520, 110);
        this.BackColor = Color.FromArgb(45, 45, 58);
        this.BorderStyle = BorderStyle.FixedSingle;
        this.Padding = new Padding(8);
        this.Margin = new Padding(8);

        // Panel trạng thái bên trái (màu sắc theo loại yêu cầu)
        pnlStatus = new Panel
        {
            Size = new Size(12, 90),
            Location = new Point(8, 10),
            BackColor = Color.Orange
        };

        // Phòng số
        lblRoom = new Label
        {
            Font = new Font("Segoe UI", 14, FontStyle.Bold),
            ForeColor = Color.White,
            Location = new Point(30, 12),
            AutoSize = true
        };

        // Loại yêu cầu
        lblType = new Label
        {
            Font = new Font("Segoe UI", 11),
            ForeColor = Color.LightSkyBlue,
            Location = new Point(30, 38),
            AutoSize = true,
            MaximumSize = new Size(380, 0)
        };

        // Thời gian
        lblTime = new Label
        {
            Font = new Font("Consolas", 9),
            ForeColor = Color.Gray,
            Location = new Point(30, 62),
            AutoSize = true
        };

        // Mô tả (nếu có)
        lblDescription = new Label
        {
            Font = new Font("Segoe UI", 9.5f),
            ForeColor = Color.LightGray,
            Location = new Point(30, 80),
            AutoSize = true,
            MaximumSize = new Size(380, 0)
        };

        // Nút Đã xử lý
        btnMarkDone = new Button
        {
            Text = "✓ ĐÃ XỬ LÝ",
            Size = new Size(110, 35),
            Location = new Point(400, 35),
            BackColor = Color.FromArgb(0, 180, 80),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9, FontStyle.Bold)
        };
        btnMarkDone.Click += BtnMarkDone_Click;

        // Thêm controls vào UserControl
        this.Controls.Add(pnlStatus);
        this.Controls.Add(lblRoom);
        this.Controls.Add(lblType);
        this.Controls.Add(lblTime);
        this.Controls.Add(lblDescription);
        this.Controls.Add(btnMarkDone);
    }

    private void UpdateUI()
    {
        if (_request == null) return;

        if (lblRoom != null) lblRoom.Text = $"Phòng {_request.RoomNumber}";

        if (lblType != null) lblType.Text = _request.Type.GetDisplayName();
        if (lblTime != null) lblTime.Text = _request.Timestamp.ToString("HH:mm:ss dd/MM");

        if (lblDescription != null)
        {
            lblDescription.Text = string.IsNullOrWhiteSpace(_request.Description) 
                ? "" 
                : $"Chi tiết: {_request.Description}";
        }

        // Đổi màu theo loại yêu cầu
        if (pnlStatus != null)
        {
            pnlStatus.BackColor = _request.Type switch
            {
                RequestType.MedicalEmergency => Color.FromArgb(220, 50, 50),   // Đỏ - Cấp cứu
                RequestType.FacilityIssue => Color.FromArgb(255, 140, 0),      // Cam - Hỏng hóc
                RequestType.FoodRequest => Color.FromArgb(50, 180, 50),        // Xanh - Ăn uống
                _ => Color.Gray
            };
        }

        // Nếu đã hủy thì đổi màu xám
        if (_request.IsCanceled)
        {
            this.BackColor = Color.FromArgb(60, 60, 60);
            if (lblType != null)
            {
                lblType.ForeColor = Color.DarkGray;
            }
        }
    }

    private void BtnMarkDone_Click(object? sender, EventArgs e)
    {
        OnMarkAsDone?.Invoke(_request);
        
        // Thay đổi giao diện nút sau khi xử lý
        if (btnMarkDone != null)
        {
            btnMarkDone.Enabled = false;
            btnMarkDone.Text = "✓ ĐÃ HOÀN THÀNH";
            btnMarkDone.BackColor = Color.FromArgb(100, 100, 100);
        }
    }

    // Tùy chọn: Cho phép refresh khi cần
    public void RefreshDisplay() => UpdateUI();
}