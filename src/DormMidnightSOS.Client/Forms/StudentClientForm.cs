using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using DormMidnightSOS.Client.Services;
using DormMidnightSOS.Common.Enums;
using DormMidnightSOS.Common.Helpers;
using DormMidnightSOS.Common.Models;

namespace DormMidnightSOS.Client.Forms;

/// <summary>
/// Form chính của Sinh viên (cũng dùng được cho Bảo vệ).
/// 4 nút cảnh báo lớn (SOS / Fire / Power / Theft) + tab Chat + tab Thông báo.
/// Khi nhận FireAlert → mở popup full-screen, lặp đến khi xác nhận sơ tán.
/// </summary>
public partial class StudentClientForm : Form
{
    private readonly TcpClientService _client = new();
    private readonly List<Packet> _notifications = new();
    private readonly Dictionary<Guid, Form> _openAlertForms = new();

    // ---- UI ----
    private Label _lblHeader = null!;
    private Label _lblStatus = null!;
    private TabControl _tabs = null!;

    // Tab Cảnh báo
    private Button _btnSos = null!;
    private Button _btnFire = null!;
    private Button _btnPower = null!;
    private Button _btnTheft = null!;
    private Button _btnCancel = null!;
    private Packet? _lastSent;

    // Tab Chat
    private RichTextBox _rtbChat = null!;
    private TextBox _txtChatInput = null!;

    // Tab Thông báo
    private ListBox _lstNotify = null!;
    private RichTextBox _rtbNotifyDetail = null!;

    public StudentClientForm()
    {
        BuildUi();
        WireEvents();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        StartLoginFlow();
    }

    private void BuildUi()
    {
        Text = "Dorm Midnight SOS — Sinh viên";
        Size = new Size(1000, 760);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        BackColor = ColorTranslator.FromHtml("#1E1E2E");
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 10);

        _lblHeader = new Label
        {
            Text = "🏢 HỆ THỐNG SOS KTX",
            Font = new Font("Segoe UI", 20, FontStyle.Bold),
            ForeColor = ColorTranslator.FromHtml("#2A9D8F"),
            Location = new Point(20, 15),
            AutoSize = true
        };
        Controls.Add(_lblHeader);

        _lblStatus = new Label
        {
            Text = "Đang khởi động...",
            Location = new Point(20, 60),
            AutoSize = true,
            ForeColor = Color.LightGray,
            Font = new Font("Segoe UI", 10)
        };
        Controls.Add(_lblStatus);

        _tabs = new TabControl { Location = new Point(20, 90), Size = new Size(950, 620) };
        Controls.Add(_tabs);

        _tabs.TabPages.Add(BuildAlertTab());
        _tabs.TabPages.Add(BuildChatTab());
        _tabs.TabPages.Add(BuildNotifyTab());
    }

    private TabPage BuildAlertTab()
    {
        var tp = new TabPage("🚨 Gửi cảnh báo") { BackColor = ColorTranslator.FromHtml("#1E1E2E") };

        _btnSos = MakeBig("🆘 SOS\nCẦN HỖ TRỢ", ColorTranslator.FromHtml("#E63939"), 0, 0);
        _btnFire = MakeBig("🔥 BÁO CHÁY", ColorTranslator.FromHtml("#FF5500"), 1, 0);
        _btnPower = MakeBig("⚡ MẤT ĐIỆN", ColorTranslator.FromHtml("#F4A300"), 0, 1);
        _btnTheft = MakeBig("🦹 BÁO TRỘM", ColorTranslator.FromHtml("#7A1FA2"), 1, 1);

        _btnSos.Click += async (_, _) => await SendAlertAsync(PacketType.SosHelp, "🚨 SOS - Cần hỗ trợ ngay", "Tôi cần giúp đỡ khẩn cấp tại phòng " + _client.Room);
        _btnFire.Click += async (_, _) => await SendAlertAsync(PacketType.FireAlert, "🔥 BÁO CHÁY", "Phát hiện cháy tại phòng " + _client.Room);
        _btnPower.Click += async (_, _) => await SendAlertAsync(PacketType.PowerOutage, "⚡ MẤT ĐIỆN", "Khu vực mất điện - cần xử lý");
        _btnTheft.Click += async (_, _) => await SendAlertAsync(PacketType.TheftAlert, "🦹 BÁO TRỘM", "Phát hiện đối tượng khả nghi gần phòng " + _client.Room);

        tp.Controls.Add(_btnSos); tp.Controls.Add(_btnFire);
        tp.Controls.Add(_btnPower); tp.Controls.Add(_btnTheft);

        _btnCancel = new Button
        {
            Text = "❌ Hủy yêu cầu vừa gửi",
            Location = new Point(40, 480),
            Size = new Size(870, 60),
            BackColor = Color.FromArgb(60, 60, 70),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 13, FontStyle.Bold),
            Visible = false,
            Cursor = Cursors.Hand
        };
        _btnCancel.Click += async (_, _) => await CancelLastAsync();
        tp.Controls.Add(_btnCancel);

        return tp;
    }

    private Button MakeBig(string text, Color c, int col, int row)
    {
        var b = new Button
        {
            Text = text,
            Location = new Point(40 + col * 450, 30 + row * 220),
            Size = new Size(420, 200),
            BackColor = c,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 22, FontStyle.Bold),
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand
        };
        b.FlatAppearance.BorderSize = 0;
        return b;
    }

    private TabPage BuildChatTab()
    {
        var tp = new TabPage("💬 Chat với Quản lý") { BackColor = ColorTranslator.FromHtml("#1E1E2E") };

        _rtbChat = new RichTextBox
        {
            Location = new Point(10, 10),
            Size = new Size(920, 480),
            BackColor = ColorTranslator.FromHtml("#0F0F1A"),
            ForeColor = Color.White,
            ReadOnly = true,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Segoe UI", 10)
        };
        tp.Controls.Add(_rtbChat);

        _txtChatInput = new TextBox
        {
            Location = new Point(10, 500),
            Size = new Size(750, 40),
            Font = new Font("Segoe UI", 11),
            BackColor = ColorTranslator.FromHtml("#161625"),
            ForeColor = Color.White
        };
        _txtChatInput.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; await SendChatAsync(); }
        };
        tp.Controls.Add(_txtChatInput);

        var btnSend = new Button
        {
            Text = "Gửi",
            Location = new Point(770, 500),
            Size = new Size(160, 40),
            BackColor = ColorTranslator.FromHtml("#2A9D8F"),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 11, FontStyle.Bold)
        };
        btnSend.Click += async (_, _) => await SendChatAsync();
        tp.Controls.Add(btnSend);
        return tp;
    }

    private TabPage BuildNotifyTab()
    {
        var tp = new TabPage("📢 Thông báo") { BackColor = ColorTranslator.FromHtml("#1E1E2E") };

        _lstNotify = new ListBox
        {
            Location = new Point(10, 10),
            Size = new Size(360, 530),
            BackColor = ColorTranslator.FromHtml("#161625"),
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 10),
            BorderStyle = BorderStyle.FixedSingle
        };
        _lstNotify.SelectedIndexChanged += (_, _) =>
        {
            int i = _lstNotify.SelectedIndex;
            if (i < 0 || i >= _notifications.Count) return;
            var p = _notifications[i];
            _rtbNotifyDetail.Clear();
            _rtbNotifyDetail.AppendText($"📢 {p.Title}\n");
            _rtbNotifyDetail.AppendText($"⏱ {p.Timestamp:dd/MM HH:mm:ss}    ✦ Mức ưu tiên: {p.Priority}\n");
            _rtbNotifyDetail.AppendText($"🎯 Phạm vi: {p.Scope}\n\n");
            _rtbNotifyDetail.AppendText(p.Content);
        };
        tp.Controls.Add(_lstNotify);

        _rtbNotifyDetail = new RichTextBox
        {
            Location = new Point(380, 10),
            Size = new Size(550, 530),
            BackColor = ColorTranslator.FromHtml("#0F0F1A"),
            ForeColor = Color.White,
            ReadOnly = true,
            Font = new Font("Segoe UI", 11),
            BorderStyle = BorderStyle.FixedSingle
        };
        tp.Controls.Add(_rtbNotifyDetail);
        return tp;
    }

    // ============================================================
    // EVENTS
    // ============================================================
    private void WireEvents()
    {
        _client.OnPacketReceived += OnPacket;
        _client.OnStatus += SetStatus;
    }

    private async void StartLoginFlow()
    {
        using var login = new LoginForm();
        if (login.ShowDialog(this) != DialogResult.OK)
        {
            Close();
            return;
        }

        bool ok = await _client.ConnectAsync(login.StudentId, login.DisplayName, login.Room, login.Role, login.Host);
        if (!ok)
        {
            MessageBox.Show("Không thể kết nối đến Server tại " + login.Host, "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
            return;
        }
        Text = $"Dorm SOS — {login.Role} {login.DisplayName} (phòng {login.Room})";
        SetStatus($"✅ Đã kết nối với tư cách {login.Role} - phòng {login.Room}");
    }

    private void SetStatus(string msg)
    {
        if (IsDisposed || !IsHandleCreated) return;
        if (InvokeRequired) { try { BeginInvoke((Action<string>)SetStatus, msg); } catch { } return; }
        _lblStatus.Text = msg;
        _lblStatus.ForeColor = msg.Contains("❌") ? Color.OrangeRed : Color.LightGreen;
    }

    private void OnPacket(Packet p)
    {
        if (IsDisposed || !IsHandleCreated) return;
        if (InvokeRequired) { try { BeginInvoke((Action<Packet>)OnPacket, p); } catch { } return; }

        switch (p.Type)
        {
            case PacketType.HelloAck:
                SetStatus($"✅ Server đã đăng ký phiên: {p.Content}");
                break;

            case PacketType.HeartbeatAck:
                /* im lặng */
                break;

            case PacketType.SosHelp:
                ShowAlertPopup(p, ColorTranslator.FromHtml("#7A1F4A"), "🆘 SOS - CÓ NGƯỜI CẦN HỖ TRỢ");
                break;

            case PacketType.FireAlert:
                ShowAlertPopup(p, ColorTranslator.FromHtml("#7E1A1A"), "🔥 CẢNH BÁO CHÁY");
                break;

            case PacketType.PowerOutage:
                ShowAlertPopup(p, ColorTranslator.FromHtml("#1F4F5B"), "⚡ MẤT ĐIỆN");
                break;

            case PacketType.TheftAlert:
                ShowAlertPopup(p, ColorTranslator.FromHtml("#5B3A1F"), "🦹 BÁO TRỘM");
                break;

            case PacketType.Notification:
                AddNotification(p);
                break;

            case PacketType.ChatMessage:
                AppendChat(p);
                break;

            case PacketType.Response:
                if (!string.IsNullOrEmpty(p.Title))
                    AppendChatSystem($"📩 {p.Title}: {p.Content}");
                break;
        }
    }

    // ============================================================
    // ALERT POPUP (full-screen)
    // - Luôn có nút "✅ Đã đọc" để mọi client đóng popup
    // - Nếu client trong phạm vi tác động và alert RequireAck → có thêm
    //   nút hành động (TÔI ĐÃ SƠ TÁN / TÔI SẼ HỖ TRỢ) để gửi Ack về server.
    //   Server sẽ dùng các Ack này để dừng Alarm Loop.
    // ============================================================
    private void ShowAlertPopup(Packet p, Color bg, string headerText)
    {
        // Nếu đã có popup cho cùng alert id thì không mở thêm
        if (_openAlertForms.ContainsKey(p.Id)) return;

        bool inScope = p.IsTargetedAt(_client.Room, _client.Building, _client.Floor, _client.Role);
        bool isStaff = _client.Role == UserRole.Manager || _client.Role == UserRole.Security;
        bool needsAction = p.RequireAck && (inScope && !isStaff);   // chỉ SV trong-scope mới có nút action

        var f = new Form
        {
            Text = headerText,
            FormBorderStyle = FormBorderStyle.None,
            WindowState = FormWindowState.Maximized,
            BackColor = bg,
            ForeColor = Color.White,
            TopMost = true,
            StartPosition = FormStartPosition.CenterScreen
        };

        var lblBigTitle = new Label
        {
            Text = headerText,
            Font = new Font("Segoe UI", 44, FontStyle.Bold),
            Dock = DockStyle.Top,
            Height = 110,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = Color.White
        };

        // Banner nhỏ trạng thái phạm vi
        var lblScopeBanner = new Label
        {
            Text = inScope
                ? $"🟥 BẠN ĐANG TRONG PHẠM VI TÁC ĐỘNG • {p.GetScopeDescription()}"
                : $"🔵 Chỉ thông báo • Phạm vi tác động: {p.GetScopeDescription()}",
            Font = new Font("Segoe UI", 16, FontStyle.Bold),
            Dock = DockStyle.Top,
            Height = 50,
            TextAlign = ContentAlignment.MiddleCenter,
            BackColor = inScope ? Color.FromArgb(255, 80, 80) : Color.FromArgb(40, 80, 140),
            ForeColor = Color.White
        };

        var lblInner = new Label
        {
            Text = $"{p.Title}\n\n{p.Content}\n\n📍 Nguồn cảnh báo: phòng {p.Room} (tòa {p.Building}{(p.Floor > 0 ? ", tầng " + p.Floor : "")})\n👤 Gửi bởi: {p.SenderName}\n⏱ {p.Timestamp:HH:mm:ss}",
            Font = new Font("Segoe UI", 20, FontStyle.Regular),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter,
            ForeColor = Color.WhiteSmoke
        };

        var pnlBtn = new Panel { Dock = DockStyle.Bottom, Height = 150, BackColor = bg };

        // Nút "Đã đọc" (luôn có, mọi client)
        var btnRead = new Button
        {
            Text = "✅ ĐÃ ĐỌC",
            Size = new Size(360, 90),
            BackColor = Color.White,
            ForeColor = Color.Black,
            Font = new Font("Segoe UI", 18, FontStyle.Bold),
            FlatStyle = FlatStyle.Flat
        };
        btnRead.FlatAppearance.BorderSize = 0;
        btnRead.Click += (_, _) => f.Close();

        // Nút hành động (chỉ khi in-scope và RequireAck): gửi AlertAck về server
        Button? btnAction = null;
        if (needsAction)
        {
            btnAction = new Button
            {
                Text = p.Type == PacketType.SosHelp ? "🤝 TÔI SẼ HỖ TRỢ" : "🏃 TÔI ĐÃ SƠ TÁN",
                Size = new Size(420, 90),
                BackColor = Color.Gold,
                ForeColor = Color.Black,
                Font = new Font("Segoe UI", 18, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat
            };
            btnAction.FlatAppearance.BorderSize = 0;
            btnAction.Click += async (_, _) =>
            {
                await _client.SendAsync(new Packet
                {
                    Type = PacketType.AlertAck,
                    RefId = p.Id,
                    Sender = _client.StudentId,
                    SenderName = _client.DisplayName,
                    Room = _client.Room,
                    Content = $"{_client.Room} đã xác nhận"
                });
                f.Close();
            };
        }

        // Layout 2 nút giữa panel
        int screenW = Screen.PrimaryScreen?.Bounds.Width ?? 1280;
        if (btnAction != null)
        {
            int gap = 30;
            int totalW = btnRead.Width + btnAction.Width + gap;
            int startX = (screenW - totalW) / 2;
            btnAction.Location = new Point(startX, 30);
            btnRead.Location = new Point(startX + btnAction.Width + gap, 30);
            pnlBtn.Controls.Add(btnAction);
        }
        else
        {
            btnRead.Location = new Point((screenW - btnRead.Width) / 2, 30);
        }
        pnlBtn.Controls.Add(btnRead);

        // Thứ tự Add: bottom panel trước (Dock.Bottom), rồi Fill, rồi Top trên cùng
        f.Controls.Add(lblInner);     // Dock.Fill
        f.Controls.Add(pnlBtn);       // Dock.Bottom
        f.Controls.Add(lblScopeBanner); // Dock.Top (sẽ ở dưới lblBigTitle vì add sau)
        f.Controls.Add(lblBigTitle);  // Dock.Top (đẩy lên đầu cùng)

        f.FormClosed += (_, _) => _openAlertForms.Remove(p.Id);
        _openAlertForms[p.Id] = f;

        try
        {
            System.Media.SystemSounds.Hand.Play();
            for (int i = 0; i < (inScope ? 3 : 1); i++)
                Console.Beep(p.Type == PacketType.FireAlert ? 1200 : 800, inScope ? 250 : 150);
        }
        catch { }

        // Cũng thêm vào tab Thông báo để xem lại sau
        AddNotification(p);
        f.Show();
    }

    // ============================================================
    // CHAT
    // ============================================================
    private async Task SendChatAsync()
    {
        var text = _txtChatInput.Text?.Trim();
        if (string.IsNullOrEmpty(text)) return;
        if (!_client.IsConnected)
        {
            MessageBox.Show("Chưa kết nối Server.");
            return;
        }
        var p = new Packet
        {
            Type = PacketType.ChatMessage,
            Sender = _client.StudentId,
            SenderName = _client.DisplayName,
            Role = _client.Role,
            Room = _client.Room,
            Content = text
        };
        bool sent = await _client.SendAsync(p);
        if (sent)
        {
            AppendChatLine("Bạn", text, Color.LightSkyBlue);
            _txtChatInput.Clear();
        }
    }

    private void AppendChat(Packet p)
        => AppendChatLine(p.SenderName ?? p.Sender, p.Content,
            p.Role == UserRole.Manager ? Color.LightGreen : Color.LightSkyBlue);

    private void AppendChatLine(string from, string content, Color who)
    {
        _rtbChat.SelectionStart = _rtbChat.TextLength;
        _rtbChat.SelectionColor = who;
        _rtbChat.AppendText($"[{DateTime.Now:HH:mm:ss}] {from}: ");
        _rtbChat.SelectionColor = Color.White;
        _rtbChat.AppendText(content + "\n");
        _rtbChat.ScrollToCaret();
    }

    private void AppendChatSystem(string content)
    {
        _rtbChat.SelectionStart = _rtbChat.TextLength;
        _rtbChat.SelectionColor = Color.Yellow;
        _rtbChat.AppendText(content + "\n");
        _rtbChat.SelectionColor = Color.White;
    }

    // ============================================================
    // NOTIFICATION
    // ============================================================
    private void AddNotification(Packet p)
    {
        _notifications.Insert(0, p);
        var label = $"[{p.Timestamp:dd/MM HH:mm}] P{p.Priority} {p.Title}";
        _lstNotify.Items.Insert(0, label);
        _lstNotify.SelectedIndex = 0;

        if (p.Priority >= 2)
        {
            try { System.Media.SystemSounds.Exclamation.Play(); } catch { }
        }
    }

    // ============================================================
    // SEND ALERT
    // ============================================================
    private async Task SendAlertAsync(PacketType type, string title, string content)
    {
        if (!_client.IsConnected) { MessageBox.Show("Chưa kết nối Server."); return; }
        var (b, f, _) = RoomCode.Parse(_client.Room);
        var p = new Packet
        {
            Type = type,
            Sender = _client.StudentId,
            SenderName = _client.DisplayName,
            Role = _client.Role,
            Building = b,
            Floor = f,
            Room = _client.Room,
            Title = title,
            Content = content,
            Priority = type == PacketType.FireAlert || type == PacketType.SosHelp ? 3 : 2
        };
        bool ok = await _client.SendAsync(p);
        if (ok)
        {
            _lastSent = p;
            _btnCancel.Visible = true;
            SetStatus($"✅ Đã gửi {type} ({_client.Room})");
        }
    }

    private async Task CancelLastAsync()
    {
        if (_lastSent == null) return;
        await _client.SendAsync(new Packet
        {
            Type = PacketType.Cancel,
            RefId = _lastSent.Id,
            Sender = _client.StudentId,
            Room = _client.Room,
            Content = "Hủy yêu cầu trước đó"
        });
        SetStatus("Đã hủy yêu cầu " + _lastSent.Type);
        _lastSent = null;
        _btnCancel.Visible = false;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _client.Dispose();
        base.OnFormClosing(e);
    }
}
