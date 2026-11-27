using System.ComponentModel;
using System.Windows.Forms.Automation;

namespace CrimeCity.Releaser;

/// <summary>
/// The releaser's window. Everything is a standard control, so screen readers read it as they read any Windows dialog: each label comes just before its control in the tab order and carries an Alt-key mnemonic, and the script's steps are announced through UI Automation notifications as they happen, without moving focus.
/// </summary>
public sealed class ReleaserForm : Form
{
    private const string Title = "CrimeCity releaser";

    private readonly ScriptRunner _runner;
    private readonly string _repositoryName;
    private readonly TableLayoutPanel _layout = new() { Dock = DockStyle.Fill, ColumnCount = 2, AutoScroll = true, Padding = new Padding(10) };
    private readonly ListBox _releases = new() { Height = 120, Dock = DockStyle.Fill };
    private readonly Button _refresh = new() { Text = "Re&fresh the list", AutoSize = true };
    private readonly TextBox _version = new() { Dock = DockStyle.Fill };
    private readonly TextBox _notes = new() { Multiline = true, AcceptsReturn = true, Height = 70, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical };
    private readonly CheckBox _installer = new() { Text = "Upload the &installer for new players", AutoSize = true };
    private readonly CheckBox _portable = new() { Text = "Upload the &portable zip for new players", AutoSize = true };
    private readonly CheckBox _dryRun = new() { Text = "&Dry run: build and package, but publish nothing", AutoSize = true };
    private readonly Button _release = new() { Text = "&Release", AutoSize = true };
    private readonly CheckBox _restoreCode = new() { Text = "Also restore the game's &code to that version, so later work carries on from it", AutoSize = true };
    private readonly Button _rollback = new() { Text = "Roll players &back to the selected release", AutoSize = true };
    private readonly Button _stop = new() { Text = "&Stop", AutoSize = true, Enabled = false };
    private readonly Label _status = new() { Text = "Ready.", AutoSize = true };
    private readonly ListBox _output = new() { Height = 180, Dock = DockStyle.Fill, HorizontalScrollbar = true };
    private readonly List<string> _lines = [];
    private int _tabIndex;
    private bool _stopping;

    public ReleaserForm(string repositoryRoot)
    {
        _runner = new ScriptRunner(repositoryRoot);
        _repositoryName = GitHubReleases.RepositoryName(repositoryRoot);
        Text = Title;
        ClientSize = new Size(760, 700);
        MinimumSize = new Size(520, 480);

        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRow("R&eleases on GitHub", _releases);
        AddWide(_refresh);
        AddRow("&Version", _version);
        AddRow("&Notes", _notes);
        AddWide(_installer);
        AddWide(_portable);
        AddWide(_dryRun);
        AddWide(_release);
        AddWide(new Label { Text = "Rolling back publishes the release selected in the list as the version above, so players get it as an ordinary update.", AutoSize = true, MaximumSize = new Size(700, 0) }, focusable: false);
        AddWide(_restoreCode);
        AddWide(_rollback);
        AddWide(_stop);
        AddWide(_status, focusable: false);
        AddRow("&Output", _output);
        Controls.Add(_layout);

        _refresh.Click += async (_, _) => await RefreshReleasesAsync();
        _release.Click += async (_, _) => await ReleaseAsync();
        _rollback.Click += async (_, _) => await RollbackAsync();
        _stop.Click += (_, _) => Stop();
        _runner.LinePrinted += line => BeginInvoke(() => AddLine(line));
        Shown += async (_, _) => await RefreshReleasesAsync();
        FormClosing += OnClosing;
    }

    // A label and its control on one row, the label first in the tab order, so its mnemonic moves to the control and screen readers take it as the control's name.
    private void AddRow(string label, Control control)
    {
        var caption = new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left | AnchorStyles.Top, Margin = new Padding(3, 6, 3, 3), TabIndex = _tabIndex++ };
        control.AccessibleName = label.Replace("&", "", StringComparison.Ordinal);
        control.TabIndex = _tabIndex++;
        _layout.Controls.Add(caption);
        _layout.Controls.Add(control);
    }

    private void AddWide(Control control, bool focusable = true)
    {
        control.TabIndex = _tabIndex++;
        control.TabStop = focusable && control is not Label;
        _layout.Controls.Add(control);
        _layout.SetColumnSpan(control, 2);
    }

    private async Task RefreshReleasesAsync()
    {
        _refresh.Enabled = false;
        try
        {
            IReadOnlyList<ReleaseEntry> releases = await GitHubReleases.ListAsync(_repositoryName);
            _releases.Items.Clear();
            foreach (ReleaseEntry release in releases)
                _releases.Items.Add(release);
            _version.Text = GitHubReleases.NextVersion(releases);
            SetStatus($"{releases.Count} releases. The next version is {_version.Text}.", announce: false);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or System.Text.Json.JsonException)
        {
            SetStatus($"Couldn't read the releases: {ex.Message}", announce: true);
        }
        finally
        {
            _refresh.Enabled = !_runner.IsRunning;
        }
    }

    private Task ReleaseAsync()
    {
        var options = new ReleaseOptions(_version.Text, _notes.Text, _installer.Checked, _portable.Checked, _dryRun.Checked, RollbackTo: null, RestoreCode: false);
        return RunAsync(options, $"Publish CrimeCity {VersionText()} to everyone who has it?");
    }

    private Task RollbackAsync()
    {
        if (_releases.SelectedItem is not ReleaseEntry { IsDraft: false, Version: not null } target)
        {
            MessageBox.Show(this, "Choose a published release in the list first.", Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return Task.CompletedTask;
        }
        if (target.IsLatest)
        {
            MessageBox.Show(this, $"{target.Tag} is already the latest release.", Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return Task.CompletedTask;
        }
        string rollbackTo = target.Version.ToString(3);
        var options = new ReleaseOptions(_version.Text, _notes.Text, _installer.Checked, _portable.Checked, _dryRun.Checked, rollbackTo, _restoreCode.Checked);
        string code = _restoreCode.Checked ? " Your game code will also be restored to that version in a new commit." : " Your code stays as it is.";
        return RunAsync(options, $"Roll everyone back to {target.Tag}, published as {VersionText()}?{code}");
    }

    private string VersionText() => string.IsNullOrWhiteSpace(_version.Text) ? "the next version" : _version.Text.Trim();

    private async Task RunAsync(ReleaseOptions options, string confirmation)
    {
        if (!options.DryRun && MessageBox.Show(this, confirmation, Title, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;

        _lines.Clear();
        _output.Items.Clear();
        _stopping = false;
        SetBusy(true);
        SetStatus(options.DryRun ? "Starting the dry run." : "Starting the release.", announce: true);
        int exitCode;
        try
        {
            exitCode = await _runner.RunAsync(options);
        }
        catch (Win32Exception)
        {
            SetBusy(false);
            SetStatus("PowerShell 7 isn't installed, or pwsh isn't on the path.", announce: true);
            return;
        }
        SetBusy(false);

        if (exitCode == 0)
        {
            // From the line saying it's done to the end: the result, and for a real release the download links.
            int from = _lines.FindLastIndex(line => line.StartsWith("Released CrimeCity", StringComparison.Ordinal) || line.StartsWith("Dry run finished", StringComparison.Ordinal));
            string summary = string.Join(Environment.NewLine, from >= 0 ? _lines.Skip(from) : _lines.TakeLast(5));
            SetStatus(from >= 0 ? _lines[from] : "Finished.", announce: true);
            MessageBox.Show(this, summary + Environment.NewLine + Environment.NewLine + "Ctrl+C copies this message.", Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        else
        {
            string message = _stopping ? "Stopped." : ScriptOutput.ErrorMessage(_lines) ?? $"It stopped with exit code {exitCode}; the output has the details.";
            SetStatus(message, announce: true);
            MessageBox.Show(this, message, Title, MessageBoxButtons.OK, _stopping ? MessageBoxIcon.Information : MessageBoxIcon.Error);
        }
        await RefreshReleasesAsync();
    }

    private void AddLine(string line)
    {
        _lines.Add(line);
        _output.Items.Add(line);
        if (ScriptOutput.IsMilestone(line))
            SetStatus(line, announce: true);
    }

    private void SetStatus(string text, bool announce)
    {
        _status.Text = text;
        if (announce && _status.IsHandleCreated)
            _status.AccessibilityObject.RaiseAutomationNotification(AutomationNotificationKind.Other, AutomationNotificationProcessing.ImportantMostRecent, text);
    }

    private void SetBusy(bool busy)
    {
        foreach (Control control in new Control[] { _releases, _refresh, _version, _notes, _installer, _portable, _dryRun, _release, _restoreCode, _rollback })
            control.Enabled = !busy;
        _stop.Enabled = busy;
        if (busy)
            _stop.Focus();
    }

    private bool ConfirmStop() =>
        MessageBox.Show(this, "Stop the release? An upload stopped partway leaves an unfinished draft on GitHub, which the next release replaces.", Title, MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

    private void Stop()
    {
        if (!_runner.IsRunning || !ConfirmStop())
            return;
        _stopping = true;
        _runner.Stop();
    }

    private void OnClosing(object? sender, FormClosingEventArgs e)
    {
        if (!_runner.IsRunning)
            return;
        if (ConfirmStop())
        {
            _stopping = true;
            _runner.Stop();
        }
        else
        {
            e.Cancel = true;
        }
    }
}
