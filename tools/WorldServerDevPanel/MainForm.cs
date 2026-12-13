using System.Diagnostics;
using System.Text;

namespace Gods.WorldServerDevPanel;

sealed class MainForm : Form
{
    readonly RichTextBox logBox = new();
    readonly Button btnStart = new() { Text = "Start server", Width = 110 };
    readonly Button btnStop = new() { Text = "Stop server", Width = 110, Enabled = false };
    readonly Button btnClear = new() { Text = "Clear log", Width = 90 };
    readonly Button btnData = new() { Text = "Open data\\", Width = 100 };
    readonly Button btnBuild = new() { Text = "Build server", Width = 100 };
    readonly Button btnBackupDb = new() { Text = "Backup DB", Width = 90 };
    readonly Button btnListPlayers = new() { Text = "List players", Width = 90 };
    readonly Button btnDeletePlayer = new() { Text = "Delete player", Width = 100 };
    readonly Button btnWipePlayers = new() { Text = "Wipe all players", Width = 110 };
    readonly TextBox txtPlayerId = new() { Width = 280, PlaceholderText = "UGS player id (from /me logs)" };
    readonly Label status = new() { AutoSize = true, Text = "Stopped", ForeColor = Color.DarkRed };
    readonly CheckBox chkAutoScroll = new() { Text = "Auto-scroll", Checked = true, AutoSize = true };
    readonly string worldServerDir;
    Process? serverProcess;

    public MainForm()
    {
        Text = "Gods World Server (local dev)";
        Width = 980;
        Height = 720;
        StartPosition = FormStartPosition.CenterScreen;

        worldServerDir = RepoPaths.FindWorldServerDirectory()
            ?? throw new InvalidOperationException("Could not find world-server/WorldServer.csproj next to the repo.");

        var top = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 44,
            Padding = new Padding(8, 8, 8, 4),
            WrapContents = false,
        };
        top.Controls.AddRange([btnStart, btnStop, btnClear, btnBuild, btnData, chkAutoScroll, status]);

        var playerRow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 40,
            Padding = new Padding(8, 4, 8, 8),
            WrapContents = false,
        };
        playerRow.Controls.Add(new Label { Text = "Player:", AutoSize = true, Padding = new Padding(0, 6, 4, 0) });
        playerRow.Controls.Add(txtPlayerId);
        playerRow.Controls.AddRange([btnListPlayers, btnBackupDb, btnDeletePlayer, btnWipePlayers]);

        logBox.Dock = DockStyle.Fill;
        logBox.ReadOnly = true;
        logBox.BackColor = Color.FromArgb(24, 24, 28);
        logBox.ForeColor = Color.FromArgb(220, 220, 220);
        logBox.Font = new Font(FontFamily.GenericMonospace, 9f);
        logBox.BorderStyle = BorderStyle.None;
        logBox.WordWrap = false;

        Controls.Add(logBox);
        Controls.Add(playerRow);
        Controls.Add(top);

        btnStart.Click += (_, _) => StartServer();
        btnStop.Click += (_, _) => StopServer();
        btnClear.Click += (_, _) => logBox.Clear();
        btnData.Click += (_, _) => OpenDataFolder();
        btnBuild.Click += async (_, _) => await BuildServerAsync();
        btnBackupDb.Click += (_, _) => RunDbAction(BackupDatabase);
        btnListPlayers.Click += (_, _) => RunDbAction(ListPlayers);
        btnDeletePlayer.Click += (_, _) => RunDbAction(DeletePlayer);
        btnWipePlayers.Click += (_, _) => RunDbAction(WipeAllPlayers);
        FormClosing += (_, e) =>
        {
            if (serverProcess == null) return;
            StopServer();
            if (serverProcess != null && !serverProcess.HasExited)
            {
                e.Cancel = true;
                AppendLine("[panel] Still stopping server… try again in a moment.");
            }
        };

        AppendLine($"World server: {worldServerDir}");
        AppendLine("Unity should use http://localhost:5080 (WorldServerSettings).");
        AppendLine("Play Mode → every API call appears below when DevHttpTrace is on.");
        AppendLine("Stop the server before Backup / Delete player (SQLite file lock).");
        AppendLine("");
    }

    bool ServerRunning => serverProcess != null && !serverProcess.HasExited;

    void RunDbAction(Action action)
    {
        try
        {
            if (ServerRunning)
            {
                AppendLine("[panel] Stop the server first so SQLite isn't locked.", Color.OrangeRed);
                return;
            }
            action();
        }
        catch (Exception ex)
        {
            AppendLine("[panel] " + ex.Message, Color.OrangeRed);
        }
    }

    void BackupDatabase()
    {
        string dest = PlayerSqliteAdmin.BackupDatabaseFile(worldServerDir);
        AppendLine("[panel] Database backed up to:", Color.LightGreen);
        AppendLine(dest);
    }

    void ListPlayers()
    {
        var ids = PlayerSqliteAdmin.ListPlayerIds(worldServerDir);
        if (ids.Count == 0)
        {
            AppendLine("[panel] No players in database (play once with server running).");
            return;
        }
        AppendLine($"[panel] {ids.Count} player(s):");
        foreach (var id in ids)
            AppendLine("  " + id);
        if (string.IsNullOrWhiteSpace(txtPlayerId.Text))
            txtPlayerId.Text = ids[^1];
    }

    void DeletePlayer()
    {
        string id = txtPlayerId.Text.Trim();
        if (string.IsNullOrEmpty(id))
        {
            AppendLine("[panel] Enter a player id (List players or copy from /me log).", Color.OrangeRed);
            return;
        }
        var ok = MessageBox.Show(
            "Delete ALL server save data for this player?\n\n" + id + "\n\n(Unity RESET ALL does not do this.)",
            "Delete player",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);
        if (ok != DialogResult.Yes) return;

        int n = PlayerSqliteAdmin.DeletePlayer(worldServerDir, id);
        AppendLine($"[panel] Deleted {n} row(s) for player {id}.", Color.LightGreen);
    }

    void WipeAllPlayers()
    {
        var ok = MessageBox.Show(
            "Delete every player row (all accounts) from SQLite?\n\nMap castles/sites/bosses on the shard are kept.",
            "Wipe all players",
            MessageBoxButtons.YesNo,
            MessageBoxIcon.Warning);
        if (ok != DialogResult.Yes) return;

        int n = PlayerSqliteAdmin.WipeAllPlayerData(worldServerDir);
        AppendLine($"[panel] Wiped {n} row(s) from player tables.", Color.LightGreen);
    }

    void StartServer()
    {
        if (serverProcess != null && !serverProcess.HasExited)
        {
            AppendLine("[panel] Server already running.");
            return;
        }

        var psi = new ProcessStartInfo
        {
            FileName = "dotnet",
            Arguments = "run --project \"" + Path.Combine(worldServerDir, "WorldServer.csproj") + "\"",
            WorkingDirectory = worldServerDir,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        psi.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        psi.Environment["DOTNET_ENVIRONMENT"] = "Development";

        serverProcess = new Process { StartInfo = psi, EnableRaisingEvents = true };
        serverProcess.OutputDataReceived += (_, e) => { if (e.Data != null) AppendLine(e.Data); };
        serverProcess.ErrorDataReceived += (_, e) => { if (e.Data != null) AppendLine(e.Data, Color.OrangeRed); };
        serverProcess.Exited += (_, _) => BeginInvoke(() =>
        {
            status.Text = "Stopped";
            status.ForeColor = Color.DarkRed;
            btnStart.Enabled = true;
            btnStop.Enabled = false;
            AppendLine("[panel] Server process exited.");
            serverProcess?.Dispose();
            serverProcess = null;
        });

        try
        {
            serverProcess.Start();
            serverProcess.BeginOutputReadLine();
            serverProcess.BeginErrorReadLine();
            status.Text = $"Running (PID {serverProcess.Id})";
            status.ForeColor = Color.DarkGreen;
            btnStart.Enabled = false;
            btnStop.Enabled = true;
            AppendLine("[panel] Started dotnet run (Development + HTTP trace).");
        }
        catch (Exception ex)
        {
            AppendLine("[panel] Failed to start: " + ex.Message, Color.OrangeRed);
            serverProcess?.Dispose();
            serverProcess = null;
        }
    }

    void StopServer()
    {
        if (serverProcess == null || serverProcess.HasExited)
        {
            serverProcess?.Dispose();
            serverProcess = null;
            status.Text = "Stopped";
            status.ForeColor = Color.DarkRed;
            btnStart.Enabled = true;
            btnStop.Enabled = false;
            return;
        }

        AppendLine("[panel] Stopping server…");
        try
        {
            if (!serverProcess.CloseMainWindow())
                serverProcess.Kill(entireProcessTree: true);
        }
        catch
        {
            try { serverProcess.Kill(entireProcessTree: true); } catch { /* ignore */ }
        }
    }

    async Task BuildServerAsync()
    {
        btnBuild.Enabled = false;
        AppendLine("[panel] dotnet build…");
        var psi = new ProcessStartInfo
        {
            FileName = "dotnet",
            Arguments = "build \"" + Path.Combine(worldServerDir, "WorldServer.csproj") + "\"",
            WorkingDirectory = worldServerDir,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        using var p = Process.Start(psi);
        if (p == null) return;
        string stdout = await p.StandardOutput.ReadToEndAsync();
        string stderr = await p.StandardError.ReadToEndAsync();
        await p.WaitForExitAsync();
        foreach (var line in stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            AppendLine(line.TrimEnd());
        foreach (var line in stderr.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            AppendLine(line.TrimEnd(), Color.OrangeRed);
        AppendLine(p.ExitCode == 0 ? "[panel] Build OK." : "[panel] Build failed.", p.ExitCode == 0 ? Color.LightGreen : Color.OrangeRed);
        btnBuild.Enabled = true;
    }

    void OpenDataFolder()
    {
        string path = Path.Combine(worldServerDir, "data");
        Directory.CreateDirectory(path);
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }

    void AppendLine(string line, Color? color = null)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => AppendLine(line, color));
            return;
        }

        logBox.SelectionStart = logBox.TextLength;
        logBox.SelectionLength = 0;
        logBox.SelectionColor = color ?? Color.FromArgb(220, 220, 220);
        logBox.AppendText(line + Environment.NewLine);
        if (chkAutoScroll.Checked)
        {
            logBox.SelectionStart = logBox.TextLength;
            logBox.ScrollToCaret();
        }
    }
}

static class RepoPaths
{
    public static string? FindWorldServerDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (int i = 0; i < 10 && dir != null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "world-server");
            if (File.Exists(Path.Combine(candidate, "WorldServer.csproj")))
                return candidate;
        }
        return null;
    }
}