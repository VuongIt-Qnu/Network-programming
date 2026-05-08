#nullable enable

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DormMidnightSOS.Common.Models;
using DormMidnightSOS.Common.Enums;
using DormMidnightSOS.Server.Services;

namespace DormMidnightSOS.Server.Forms;

public partial class ServerDashboardForm : Form
{
    private readonly TcpServerService _tcpServer;
    private readonly MulticastService _multicastService;
    private readonly List<SOSRequest> _requests = new();

    // UI Controls
    private DataGridView dgvRequests = null!;
    private Label lblStatus = null!;
    private Label lblLatestRequest = null!;
    private Button btnBroadcastCheck = null!;
    private Button btnMarkCompleted = null!;     // Nút mới: Đánh dấu đã xử lý
    private TextBox txtLog = null!;

    public ServerDashboardForm()
    {
        InitializeComponent();
        
        _tcpServer = new TcpServerService();
        _multicastService = new MulticastService();

        SetupUI();
        InitializeServer();
    }

    private void InitializeComponent()
    {
        this.SuspendLayout();
        this.Text = "Dorm Midnight SOS - Quản lý Ký túc xá";
        this.Size = new Size(1200, 820);           // Tăng nhẹ kích thước
        this.BackColor = ColorTranslator.FromHtml("#12121A"); // Nền đậm hơn một chút cho Manager
        this.StartPosition = FormStartPosition.CenterScreen;
        this.Font = new Font("Segoe UI", 11);
        this.ForeColor = Color.White;
        this.ResumeLayout(false);
    }

    private void SetupUI()
    {
        this.SuspendLayout();

        var mainBg = ColorTranslator.FromHtml("#1E1E2E");
        this.BackColor = mainBg;

        // 1. Status Label
        lblStatus = new Label
        {
            Text = "Đang khởi động Server...",
            ForeColor = ColorTranslator.FromHtml("#2A9D8F"), // Teal/Green
            Location = new Point(25, 20),
            AutoSize = true,
            Font = new Font("Segoe UI", 16, FontStyle.Bold)
        };
        this.Controls.Add(lblStatus);

        // 2. DataGridView
        dgvRequests = new DataGridView
        {
            Location = new Point(25, 70),
            Size = new Size(1130, 430),
            BackgroundColor = ColorTranslator.FromHtml("#161625"),
            ForeColor = Color.White,
            GridColor = Color.FromArgb(45, 45, 60),
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AllowUserToAddRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            RowHeadersVisible = false,
            BorderStyle = BorderStyle.None,
            ColumnHeadersHeight = 45
        };

        dgvRequests.DefaultCellStyle.BackColor = ColorTranslator.FromHtml("#1E1E2E");
        dgvRequests.DefaultCellStyle.ForeColor = Color.White;
        dgvRequests.DefaultCellStyle.SelectionBackColor = ColorTranslator.FromHtml("#3D3D5C");
        dgvRequests.DefaultCellStyle.SelectionForeColor = Color.White;
        dgvRequests.DefaultCellStyle.Padding = new Padding(5);
        
        dgvRequests.ColumnHeadersDefaultCellStyle.BackColor = ColorTranslator.FromHtml("#0F0F1A");
        dgvRequests.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        dgvRequests.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 11, FontStyle.Bold);
        dgvRequests.EnableHeadersVisualStyles = false;

        this.Controls.Add(dgvRequests);

        // 3. Nút Gửi Thông Báo Kiểm Tra Phòng
        btnBroadcastCheck = new Button
        {
            Text = "🚨 GỬI THÔNG BÁO KIỂM TRA PHÒNG",
            Location = new Point(25, 515),
            Size = new Size(1130, 75),
            Font = new Font("Segoe UI", 16, FontStyle.Bold),
            BackColor = ColorTranslator.FromHtml("#E63939"),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            FlatAppearance = { BorderSize = 0 }
        };
        btnBroadcastCheck.Click += BtnBroadcastCheck_Click;
        this.Controls.Add(btnBroadcastCheck);

        // 4. Nút Đánh dấu đã xử lý
        btnMarkCompleted = new Button
        {
            Text = "✓ ĐÁNH DẤU ĐÃ XỬ LÝ YÊU CẦU ĐANG CHỌN",
            Location = new Point(25, 605),
            Size = new Size(550, 65),
            Font = new Font("Segoe UI", 13, FontStyle.Bold),
            BackColor = ColorTranslator.FromHtml("#2A9D8F"),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            FlatAppearance = { BorderSize = 0 }
        };
        btnMarkCompleted.Click += BtnMarkCompleted_Click;
        this.Controls.Add(btnMarkCompleted);

        // 5. Latest Request
        lblLatestRequest = new Label
        {
            Text = "Chưa có yêu cầu mới",
            Location = new Point(600, 615),
            Size = new Size(550, 45),
            Font = new Font("Segoe UI", 12, FontStyle.Italic),
            ForeColor = ColorTranslator.FromHtml("#F77F00"),
            TextAlign = ContentAlignment.MiddleLeft
        };
        this.Controls.Add(lblLatestRequest);

        // 6. Log Box
        txtLog = new TextBox
        {
            Location = new Point(25, 685),
            Size = new Size(1130, 80),
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = ColorTranslator.FromHtml("#0F0F1A"),
            ForeColor = Color.FromArgb(170, 170, 180),
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            Padding = new Padding(10),
            Font = new Font("Consolas", 10)
        };
        this.Controls.Add(txtLog);

        this.ResumeLayout(true);
    }

    private void InitializeServer()
    {
        _tcpServer.OnSOSReceived += OnSOSRequestReceived;
        _tcpServer.OnClientConnected += ip => Log($"Client kết nối: {ip}");
        _tcpServer.OnClientDisconnected += ip => Log($"Client ngắt kết nối: {ip}");

        _ = _tcpServer.StartAsync();

        Log("Server đã khởi động trên port 5005");
        lblStatus.Text = "✅ HỆ THỐNG QUẢN LÝ ĐANG TRỰC - Sẵn sàng nhận SOS";
    }

    private void OnSOSRequestReceived(SOSRequest request)
    {
        if (this.InvokeRequired)
        {
            this.Invoke(new Action(() => OnSOSRequestReceived(request)));
            return;
        }

        // Nếu là yêu cầu hủy
        if (request.IsCanceled)
        {
            var existing = _requests.FirstOrDefault(r => r.RequestId == request.RequestId);
            if (existing != null)
            {
                existing.Status = RequestStatus.Canceled;
                RefreshGrid();
                Log($"Yêu cầu từ phòng {request.RoomNumber} đã bị hủy.");
            }
            return;
        }

        _requests.Insert(0, request);
        RefreshGrid();

        lblLatestRequest.Text = $"🔔 Yêu cầu mới: Phòng {request.RoomNumber} - {request.Type.GetDisplayName()}";
        
        try
        {
            PlayAlertSound();
        }
        catch { }

        Log($"Nhận SOS từ phòng {request.RoomNumber}: {request.Type.GetDisplayName()}");
    }

    private void RefreshGrid()
    {
        dgvRequests.DataSource = null;
        dgvRequests.DataSource = _requests.Select(r => new
        {
            ThoiGian = r.Timestamp.ToString("HH:mm:ss"),
            Phong = r.RoomNumber,
            LoaiYeuCau = r.Type.GetDisplayName(),
            TrangThai = r.Status switch
            {
                RequestStatus.Pending => "⏳ Chờ xử lý",
                RequestStatus.Processing => "🔄 Đang xử lý",
                RequestStatus.Completed => "✅ Đã xử lý",
                RequestStatus.Canceled => "❌ Đã hủy",
                _ => "Không xác định"
            }
        }).ToList();
    }

    private void BtnBroadcastCheck_Click(object? sender, EventArgs e)
    {
        var msg = new BroadcastMessage
        {
            Title = "🚨 THÔNG BÁO KHẨN CẤP",
            Content = "Quản lý đang thực hiện kiểm tra phòng định kỳ.\nVui lòng tắt đèn và giữ trật tự!",
            Type = BroadcastType.SecurityCheck,
            Priority = 3,
            RoomNumber = "ALL"
        };

        _ = _multicastService.SendAsync(msg);
        Log("Đã gửi thông báo kiểm tra phòng đến toàn bộ sinh viên");
        MessageBox.Show("Thông báo đã được gửi đến tất cả sinh viên!", "Thành công", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    // ==================== NÚT ĐÁNH DẤU ĐÃ XỬ LÝ ====================
    private void BtnMarkCompleted_Click(object? sender, EventArgs e)
    {
        if (dgvRequests.CurrentRow == null)
        {
            MessageBox.Show("Vui lòng chọn một yêu cầu để đánh dấu đã xử lý.", "Thông báo", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var selected = _requests.FirstOrDefault(r => 
            r.Timestamp.ToString("HH:mm:ss") == dgvRequests.CurrentRow.Cells[0].Value?.ToString() &&
            r.RoomNumber == dgvRequests.CurrentRow.Cells[1].Value?.ToString());

        if (selected != null)
        {
            selected.Status = RequestStatus.Completed;
            RefreshGrid();
            Log($"Đã đánh dấu hoàn thành yêu cầu của phòng {selected.RoomNumber}");
            
            MessageBox.Show($"Yêu cầu của phòng {selected.RoomNumber} đã được đánh dấu là ĐÃ XỬ LÝ.", 
                "Cập nhật trạng thái", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void Log(string message)
    {
        if (this.InvokeRequired)
        {
            this.Invoke(new Action(() => Log(message)));
            return;
        }

        txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}\r\n");
        txtLog.ScrollToCaret();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _tcpServer?.Stop();
        _multicastService?.Dispose();
        base.OnFormClosing(e);
    }

    // Sound
    private void PlayAlertSound() {
        System.Media.SystemSounds.Exclamation.Play();
        Console.Beep(800, 300);
        Console.Beep(1200, 400);
    }
}