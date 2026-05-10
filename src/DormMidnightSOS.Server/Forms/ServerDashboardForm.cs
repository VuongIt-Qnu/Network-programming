#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using DormMidnightSOS.Common.Constants;
using DormMidnightSOS.Common.Enums;
using DormMidnightSOS.Common.Models;
using DormMidnightSOS.Server.Services;

namespace DormMidnightSOS.Server.Forms;

/// <summary>
/// Dashboard quản lý KTX với 5 tab:
///   1) Tổng quan         (số liệu realtime + log)
///   2) Cảnh báo đang xử lý (active alerts + tiến độ ack)
///   3) Online Clients    (danh sách session)
///   4) Chat              (chọn phòng + nhắn tin với SV)
///   5) Gửi thông báo     (compose theo phòng/tầng/tòa/all)
/// </summary>
public partial class ServerDashboardForm : Form
{
    private readonly TcpServerService _tcp;
    private readonly MulticastService _multicast;

    // ---- UI ----
    private readonly System.Windows.Forms.Timer _refreshTimer = new() { Interval = 1000 };

    private TabControl _tabs = null!;
    private Label _lblHeader = null!;
    private Label _lblStats = null!;
    private TextBox _txtLog = null!;

    private DataGridView _dgvAlerts = null!;
    private DataGridView _dgvClients = null!;

    // Chat tab
    private ComboBox _cbChatRoom = null!;
    private RichTextBox _rtbChat = null!;
    private TextBox _txtChatInput = null!;

    // Notification tab
    private ComboBox _cbNotifyScope = null!;
    private TextBox _txtNotifyTarget = null!;
    private TextBox _txtNotifyTitle = null!;
    private TextBox _txtNotifyContent = null!;
    private NumericUpDown _numNotifyPriority = null!;

    public ServerDashboardForm()
    {
        _tcp = new TcpServerService();
        _multicast = new MulticastService();

        BuildUi();
        WireEvents();

        _ = _tcp.StartAsync();
        Log($"Server đã khởi động trên cổng {AppConstants.ServerPort}");
        Log("Multicast UDP sẵn sàng tại " + AppConstants.MulticastGroup + ":" + AppConstants.MulticastPort);

        _refreshTimer.Tick += (_, _) => RefreshAll();
        _refreshTimer.Start();
    }

    // ============================================================
    // BUILD UI
    // ============================================================
    private void BuildUi()
    {
        Text = "Dorm Midnight SOS — Quản lý KTX (Server)";
        Size = new Size(1280, 820);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10);
        BackColor = ColorTranslator.FromHtml("#12121A");
        ForeColor = Color.White;

        _lblHeader = new Label
        {
            Text = "🏢 HỆ THỐNG SOS KÝ TÚC XÁ — SERVER",
            Font = new Font("Segoe UI", 18, FontStyle.Bold),
            ForeColor = ColorTranslator.FromHtml("#2A9D8F"),
            Location = new Point(20, 12),
            AutoSize = true
        };
        Controls.Add(_lblHeader);

        _lblStats = new Label
        {
            Text = "...",
            Location = new Point(20, 56),
            AutoSize = true,
            Font = new Font("Consolas", 10),
            ForeColor = ColorTranslator.FromHtml("#F1FAEE")
        };
        Controls.Add(_lblStats);

        _tabs = new TabControl
        {
            Location = new Point(20, 90),
            Size = new Size(1230, 590),
            Font = new Font("Segoe UI", 10)
        };
        Controls.Add(_tabs);

        _tabs.TabPages.Add(BuildAlertsTab());
        _tabs.TabPages.Add(BuildClientsTab());
        _tabs.TabPages.Add(BuildChatTab());
        _tabs.TabPages.Add(BuildNotifyTab());

        _txtLog = new TextBox
        {
            Location = new Point(20, 690),
            Size = new Size(1230, 80),
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BackColor = ColorTranslator.FromHtml("#0F0F1A"),
            ForeColor = Color.LightGray,
            Font = new Font("Consolas", 9),
            BorderStyle = BorderStyle.FixedSingle
        };
        Controls.Add(_txtLog);
    }

    private TabPage BuildAlertsTab()
    {
        var tp = new TabPage("🚨 Cảnh báo đang hoạt động") { BackColor = ColorTranslator.FromHtml("#1E1E2E") };

        _dgvAlerts = new DataGridView
        {
            Location = new Point(10, 10),
            Size = new Size(1200, 460),
            ReadOnly = true,
            AllowUserToAddRows = false,
            BackgroundColor = ColorTranslator.FromHtml("#161625"),
            ForeColor = Color.White,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            RowHeadersVisible = false,
            BorderStyle = BorderStyle.None
        };
        StyleGrid(_dgvAlerts);
        tp.Controls.Add(_dgvAlerts);

        var btnResolve = new Button
        {
            Text = "✓ Đánh dấu đã xử lý",
            Location = new Point(10, 485),
            Size = new Size(220, 50),
            BackColor = ColorTranslator.FromHtml("#2A9D8F"),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 11, FontStyle.Bold)
        };
        btnResolve.Click += (_, _) =>
        {
            if (_dgvAlerts.CurrentRow?.Tag is ActiveAlert a) _tcp.Alerts.Resolve(a.Id);
        };
        tp.Controls.Add(btnResolve);

        var btnTestFire = new Button
        {
            Text = "🔥 Mô phỏng FIRE_ALERT (tòa A)",
            Location = new Point(250, 485),
            Size = new Size(280, 50),
            BackColor = ColorTranslator.FromHtml("#E63939"),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 11, FontStyle.Bold)
        };
        btnTestFire.Click += async (_, _) =>
        {
            var p = new Packet
            {
                Type = PacketType.FireAlert,
                Sender = "MANAGER",
                SenderName = "Quản lý",
                Role = UserRole.Manager,
                Building = "A",
                Scope = AlertScope.Building,
                Priority = 3,
                RequireAck = true,
                Title = "🔥 CẢNH BÁO CHÁY - TÒA A",
                Content = "Phát hiện khói tại tầng 2. Vui lòng sơ tán khẩn cấp."
            };
            _tcp.Alerts.Register(p);
            await _tcp.Broadcast.SendToScopeAsync(p);          // TCP fanout đã filter theo Building=A
            // KHÔNG multicast UDP vì FIRE chỉ áp dụng cho 1 tòa
        };
        tp.Controls.Add(btnTestFire);

        return tp;
    }

    private TabPage BuildClientsTab()
    {
        var tp = new TabPage("👥 Online Clients") { BackColor = ColorTranslator.FromHtml("#1E1E2E") };

        _dgvClients = new DataGridView
        {
            Location = new Point(10, 10),
            Size = new Size(1200, 530),
            ReadOnly = true,
            AllowUserToAddRows = false,
            BackgroundColor = ColorTranslator.FromHtml("#161625"),
            ForeColor = Color.White,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            RowHeadersVisible = false,
            BorderStyle = BorderStyle.None
        };
        StyleGrid(_dgvClients);
        tp.Controls.Add(_dgvClients);
        return tp;
    }

    private TabPage BuildChatTab()
    {
        var tp = new TabPage("💬 Chat với sinh viên") { BackColor = ColorTranslator.FromHtml("#1E1E2E") };

        var lblRoom = new Label { Text = "Phòng:", Location = new Point(10, 16), AutoSize = true, ForeColor = Color.White };
        tp.Controls.Add(lblRoom);

        _cbChatRoom = new ComboBox
        {
            Location = new Point(70, 12),
            Size = new Size(200, 30),
            DropDownStyle = ComboBoxStyle.DropDown,
            BackColor = ColorTranslator.FromHtml("#161625"),
            ForeColor = Color.White
        };
        _cbChatRoom.SelectedIndexChanged += (_, _) => RefreshChatHistory();
        tp.Controls.Add(_cbChatRoom);

        _rtbChat = new RichTextBox
        {
            Location = new Point(10, 50),
            Size = new Size(1200, 410),
            BackColor = ColorTranslator.FromHtml("#0F0F1A"),
            ForeColor = Color.White,
            ReadOnly = true,
            BorderStyle = BorderStyle.FixedSingle,
            Font = new Font("Segoe UI", 10)
        };
        tp.Controls.Add(_rtbChat);

        _txtChatInput = new TextBox
        {
            Location = new Point(10, 470),
            Size = new Size(1000, 40),
            Font = new Font("Segoe UI", 11),
            BackColor = ColorTranslator.FromHtml("#161625"),
            ForeColor = Color.White
        };
        _txtChatInput.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; SendChat(); }
        };
        tp.Controls.Add(_txtChatInput);

        var btnSend = new Button
        {
            Text = "Gửi",
            Location = new Point(1020, 470),
            Size = new Size(190, 40),
            BackColor = ColorTranslator.FromHtml("#2A9D8F"),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 11, FontStyle.Bold)
        };
        btnSend.Click += (_, _) => SendChat();
        tp.Controls.Add(btnSend);
        return tp;
    }

    private TabPage BuildNotifyTab()
    {
        var tp = new TabPage("📢 Gửi thông báo") { BackColor = ColorTranslator.FromHtml("#1E1E2E") };

        int y = 20;
        tp.Controls.Add(new Label { Text = "Phạm vi:", Location = new Point(20, y + 4), AutoSize = true, ForeColor = Color.White });
        _cbNotifyScope = new ComboBox
        {
            Location = new Point(110, y),
            Size = new Size(200, 30),
            DropDownStyle = ComboBoxStyle.DropDownList,
            BackColor = ColorTranslator.FromHtml("#161625"),
            ForeColor = Color.White
        };
        _cbNotifyScope.Items.AddRange(new object[] { "Toàn KTX", "Theo tòa", "Theo tầng", "Theo phòng" });
        _cbNotifyScope.SelectedIndex = 0;
        tp.Controls.Add(_cbNotifyScope);

        _txtNotifyTarget = new TextBox
        {
            Location = new Point(330, y),
            Size = new Size(220, 30),
            BackColor = ColorTranslator.FromHtml("#161625"),
            ForeColor = Color.White,
            PlaceholderText = "Tùy phạm vi: A | A1 | A101"
        };
        tp.Controls.Add(_txtNotifyTarget);

        y += 50;
        tp.Controls.Add(new Label { Text = "Tiêu đề:", Location = new Point(20, y + 4), AutoSize = true, ForeColor = Color.White });
        _txtNotifyTitle = new TextBox
        {
            Location = new Point(110, y),
            Size = new Size(800, 30),
            BackColor = ColorTranslator.FromHtml("#161625"),
            ForeColor = Color.White
        };
        tp.Controls.Add(_txtNotifyTitle);

        y += 50;
        tp.Controls.Add(new Label { Text = "Ưu tiên:", Location = new Point(20, y + 4), AutoSize = true, ForeColor = Color.White });
        _numNotifyPriority = new NumericUpDown
        {
            Location = new Point(110, y),
            Size = new Size(80, 30),
            Minimum = 1,
            Maximum = 3,
            Value = 1,
            BackColor = ColorTranslator.FromHtml("#161625"),
            ForeColor = Color.White
        };
        tp.Controls.Add(_numNotifyPriority);

        y += 50;
        tp.Controls.Add(new Label { Text = "Nội dung:", Location = new Point(20, y + 4), AutoSize = true, ForeColor = Color.White });
        _txtNotifyContent = new TextBox
        {
            Location = new Point(110, y),
            Size = new Size(1090, 220),
            Multiline = true,
            BackColor = ColorTranslator.FromHtml("#161625"),
            ForeColor = Color.White,
            ScrollBars = ScrollBars.Vertical
        };
        tp.Controls.Add(_txtNotifyContent);

        y += 240;
        var btnSend = new Button
        {
            Text = "📨 GỬI THÔNG BÁO",
            Location = new Point(110, y),
            Size = new Size(280, 50),
            BackColor = ColorTranslator.FromHtml("#F77F00"),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 12, FontStyle.Bold)
        };
        btnSend.Click += async (_, _) => await SendNotificationAsync();
        tp.Controls.Add(btnSend);

        return tp;
    }

    private static void StyleGrid(DataGridView g)
    {
        g.DefaultCellStyle.BackColor = ColorTranslator.FromHtml("#1E1E2E");
        g.DefaultCellStyle.ForeColor = Color.White;
        g.DefaultCellStyle.SelectionBackColor = ColorTranslator.FromHtml("#3D3D5C");
        g.ColumnHeadersDefaultCellStyle.BackColor = ColorTranslator.FromHtml("#0F0F1A");
        g.ColumnHeadersDefaultCellStyle.ForeColor = Color.White;
        g.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 10, FontStyle.Bold);
        g.EnableHeadersVisualStyles = false;
        g.ColumnHeadersHeight = 36;
        g.RowTemplate.Height = 30;
    }

    // ============================================================
    // EVENTS
    // ============================================================
    private void WireEvents()
    {
        _tcp.OnLog += s => Log(s);
        _tcp.OnClientConnected += s => Log($"Client kết nối: {s.Endpoint}");
        _tcp.OnClientDisconnected += s => Log($"Client ngắt: {s}");
        _tcp.Sessions.SessionAdded += _ => SafeRefresh();
        _tcp.Sessions.SessionRemoved += _ => SafeRefresh();
        _tcp.Sessions.SessionUpdated += _ => SafeRefresh();
        _tcp.Alerts.OnAlertCreated += _ => { SafeRefresh(); SafeBeep(); };
        _tcp.Alerts.OnAlertUpdated += _ => SafeRefresh();
        _tcp.Alerts.OnAlertResolved += _ => SafeRefresh();
        _tcp.Chat.OnNewMessage += _ => SafeRefreshChat();
    }

    // ============================================================
    // REFRESH
    // ============================================================
    private void SafeRefresh()
    {
        if (IsDisposed || !IsHandleCreated) return;
        if (InvokeRequired) { try { BeginInvoke((Action)RefreshAll); } catch { } }
        else RefreshAll();
    }

    private void SafeRefreshChat()
    {
        if (IsDisposed || !IsHandleCreated) return;
        if (InvokeRequired) { try { BeginInvoke((Action)RefreshChatRooms); } catch { } }
        else { RefreshChatRooms(); RefreshChatHistory(); }
    }

    private void RefreshAll()
    {
        // Header stats
        var sessions = _tcp.Sessions.All().ToList();
        int students = sessions.Count(s => s.Role == UserRole.Student);
        int managers = sessions.Count(s => s.Role == UserRole.Manager);
        int security = sessions.Count(s => s.Role == UserRole.Security);
        int alerts = _tcp.Alerts.Alerts.Count;
        int queue = _tcp.Dispatcher.PendingCount;
        _lblStats.Text = $"Online: {sessions.Count}  |  SV {students}  Quản lý {managers}  Bảo vệ {security}   ★  Active alert: {alerts}   ★  Queue: {queue}";

        // Alerts grid
        _dgvAlerts.Rows.Clear();
        if (_dgvAlerts.Columns.Count == 0)
        {
            _dgvAlerts.Columns.Add("Time", "Thời gian");
            _dgvAlerts.Columns.Add("Type", "Loại");
            _dgvAlerts.Columns.Add("Scope", "Phạm vi");
            _dgvAlerts.Columns.Add("From", "Từ phòng");
            _dgvAlerts.Columns.Add("Title", "Tiêu đề");
            _dgvAlerts.Columns.Add("Acked", "Đã xác nhận");
            _dgvAlerts.Columns.Add("Loop", "Vòng lặp");
        }
        foreach (var a in _tcp.Alerts.Alerts.OrderByDescending(x => x.CreatedAt))
        {
            var scope = a.Origin.Scope == AlertScope.RoomRange
                ? $"{a.Origin.Scope} {a.Origin.RoomFrom}-{a.Origin.RoomTo}"
                : $"{a.Origin.Scope} {a.Origin.Building}{(a.Origin.Floor > 0 ? a.Origin.Floor.ToString() : "")}";
            int idx = _dgvAlerts.Rows.Add(
                a.CreatedAt.ToString("HH:mm:ss"),
                a.Origin.Type,
                scope,
                a.Origin.Room,
                a.Origin.Title,
                a.AckedBy.Count,
                a.LoopCount);
            _dgvAlerts.Rows[idx].Tag = a;
            // Tô màu theo loại
            _dgvAlerts.Rows[idx].DefaultCellStyle.BackColor = a.Origin.Type switch
            {
                PacketType.FireAlert => ColorTranslator.FromHtml("#7E1A1A"),
                PacketType.SosHelp => ColorTranslator.FromHtml("#7A1F4A"),
                PacketType.TheftAlert => ColorTranslator.FromHtml("#5B3A1F"),
                PacketType.PowerOutage => ColorTranslator.FromHtml("#1F4F5B"),
                _ => ColorTranslator.FromHtml("#1E1E2E")
            };
        }

        // Clients grid
        if (_dgvClients.Columns.Count == 0)
        {
            _dgvClients.Columns.Add("Endpoint", "Endpoint");
            _dgvClients.Columns.Add("Role", "Vai trò");
            _dgvClients.Columns.Add("Name", "Tên");
            _dgvClients.Columns.Add("Sid", "MSSV");
            _dgvClients.Columns.Add("Room", "Phòng");
            _dgvClients.Columns.Add("Building", "Tòa");
            _dgvClients.Columns.Add("Floor", "Tầng");
            _dgvClients.Columns.Add("HB", "Heartbeat (s)");
            _dgvClients.Columns.Add("Conn", "Kết nối lúc");
        }
        _dgvClients.Rows.Clear();
        foreach (var s in sessions.OrderBy(s => s.Building).ThenBy(s => s.Floor).ThenBy(s => s.Room))
        {
            var hb = (int)(DateTime.Now - s.LastHeartbeat).TotalSeconds;
            int idx = _dgvClients.Rows.Add(
                s.Endpoint, s.Role, s.DisplayName, s.StudentId, s.Room,
                s.Building, s.Floor, hb, s.ConnectedAt.ToString("HH:mm:ss"));
            _dgvClients.Rows[idx].Tag = s;
            if (!s.IsAlive)
                _dgvClients.Rows[idx].DefaultCellStyle.BackColor = ColorTranslator.FromHtml("#3A1F1F");
        }

        RefreshChatRooms();
    }

    private void RefreshChatRooms()
    {
        var rooms = _tcp.Chat.Rooms().ToList();
        var current = _cbChatRoom.Text;
        _cbChatRoom.Items.Clear();
        foreach (var r in rooms.OrderBy(x => x)) _cbChatRoom.Items.Add(r);
        if (!string.IsNullOrEmpty(current) && _cbChatRoom.Items.Contains(current))
            _cbChatRoom.SelectedItem = current;
    }

    private void RefreshChatHistory()
    {
        var room = _cbChatRoom.Text?.Trim() ?? "";
        if (string.IsNullOrEmpty(room)) { _rtbChat.Clear(); return; }
        _rtbChat.Clear();
        foreach (var e in _tcp.Chat.History(room))
        {
            var color = e.FromRole == "MANAGER" ? Color.LightGreen : Color.LightSkyBlue;
            AppendColored(_rtbChat, $"[{e.Time:HH:mm:ss}] {e.FromRole} {e.FromName}: ", color);
            AppendColored(_rtbChat, e.Content + "\n", Color.White);
        }
        _rtbChat.ScrollToCaret();
    }

    private static void AppendColored(RichTextBox box, string text, Color c)
    {
        box.SelectionStart = box.TextLength;
        box.SelectionLength = 0;
        box.SelectionColor = c;
        box.AppendText(text);
        box.SelectionColor = box.ForeColor;
    }

    // ============================================================
    // ACTIONS
    // ============================================================
    private async void SendChat()
    {
        var room = _cbChatRoom.Text?.Trim() ?? "";
        var content = _txtChatInput.Text?.Trim() ?? "";
        if (string.IsNullOrEmpty(room) || string.IsNullOrEmpty(content)) return;

        await _tcp.Chat.SendFromManagerAsync("Quản lý KTX", room.ToUpper(), content);
        _txtChatInput.Clear();
        RefreshChatHistory();
    }

    private async Task SendNotificationAsync()
    {
        var scopeIdx = _cbNotifyScope.SelectedIndex;
        var target = _txtNotifyTarget.Text?.Trim().ToUpper() ?? "";
        var title = _txtNotifyTitle.Text?.Trim() ?? "";
        var content = _txtNotifyContent.Text?.Trim() ?? "";
        var pri = (int)_numNotifyPriority.Value;

        if (string.IsNullOrEmpty(title) || string.IsNullOrEmpty(content))
        {
            MessageBox.Show("Vui lòng nhập tiêu đề và nội dung.");
            return;
        }

        var pk = new Packet
        {
            Type = PacketType.Notification,
            Sender = "MANAGER",
            SenderName = "Quản lý KTX",
            Role = UserRole.Manager,
            Title = title,
            Content = content,
            Priority = pri,
            Timestamp = DateTime.Now
        };
        switch (scopeIdx)
        {
            case 0: pk.Scope = AlertScope.All; break;
            case 1: pk.Scope = AlertScope.Building; pk.Building = target; break;
            case 2:
                pk.Scope = AlertScope.Floor;
                if (target.Length >= 2)
                {
                    pk.Building = new string(target.TakeWhile(char.IsLetter).ToArray());
                    var rest = new string(target.SkipWhile(char.IsLetter).ToArray());
                    int.TryParse(rest, out int f);
                    pk.Floor = f;
                }
                break;
            case 3: pk.Scope = AlertScope.Room; pk.Room = target; break;
        }

        await _tcp.Broadcast.SendToScopeAsync(pk);
        // Chỉ multicast UDP khi gửi toàn KTX (scope = All).
        // Các phạm vi giới hạn (Tòa/Tầng/Phòng) không multicast để tránh client ngoài phạm vi nhận được.
        if (pk.Scope == AlertScope.All) await _multicast.SendAsync(pk);
        Log($"📨 Đã gửi notification: \"{title}\" scope={pk.Scope} (multicast={(pk.Scope == AlertScope.All ? "yes" : "no")})");
        MessageBox.Show("Đã gửi thông báo!", "OK", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void Log(string msg)
    {
        if (IsDisposed || !IsHandleCreated) return;
        if (InvokeRequired) { try { BeginInvoke((Action<string>)Log, msg); } catch { } return; }
        _txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {msg}\r\n");
    }

    private void SafeBeep()
    {
        try
        {
            System.Media.SystemSounds.Exclamation.Play();
        }
        catch { }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        _refreshTimer.Stop();
        _tcp.Stop();
        _multicast.Dispose();
        base.OnFormClosing(e);
    }
}
