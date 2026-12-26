using SoundFXStudio.Services;
using System.IO;
using System.Windows;

namespace SoundFXStudio;

public partial class MainWindow
{
    internal Func<CancellationToken, Task<StudioUpdate>> CheckRelease = StudioUpdate.Check;
    internal Func<StudioUpdate, Action<int>, CancellationToken, Task<string>> Fetch = (update, progress, token) => update.Download(progress, token);
    private StudioUpdate? candidate;
    private string? staged;
    private CancellationTokenSource? operation;

    internal void UpdateDisplay(string status, string action = "Check for updates", bool cancel = false)
    {
        UpdateStatus.Text = $"v{StudioUpdate.Current}  ·  {status}";
        UpdateAction.Content = action;
        UpdateAction.IsEnabled = action.Length > 0;
        UpdateCancel.Visibility = cancel ? Visibility.Visible : Visibility.Collapsed;
    }

    private void DiscardUpdate()
    {
        candidate = null;
        if (staged == null) return;
        try { File.Delete(staged); }
        catch (Exception ex) { System.Diagnostics.Trace.WriteLine(ex); }
        staged = null;
    }

    private void UpdateCancel_Click(object sender, RoutedEventArgs e)
    {
        if (operation != null) { canceledByUser = true; operation.Cancel(); }
        else { DiscardUpdate(); UpdateDisplay("Canceled"); }
    }

    private async void UpdateAction_Click(object sender, RoutedEventArgs e)
    {
        if (operation != null || _exitFlowRunning) return;
        using var request = new CancellationTokenSource(TimeSpan.FromSeconds(candidate == null ? 25 : 300));
        operation = request;
        try
        {
            if (candidate == null)
            {
                UpdateDisplay("Checking…", "", true);
                var latest = await CheckRelease(request.Token);
                request.Token.ThrowIfCancellationRequested();
                if (latest.Target <= StudioUpdate.Current) UpdateDisplay("Up to date");
                else
                {
                    candidate = latest;
                    UpdateDisplay($"v{latest.Target} available", "Download", true);
                }
            }
            else if (staged == null)
            {
                UpdateDisplay("Downloading…", "", true);
                staged = await Fetch(candidate, p => UpdateStatus.Text = $"Downloading v{candidate.Target} · {p}%", request.Token);
                request.Token.ThrowIfCancellationRequested();
                UpdateDisplay($"v{candidate.Target} verified", "Install and exit", true);
            }
            else
            {
                if (MessageBox.Show(this, $"Save settings, exit SoundFX and install v{candidate.Target}? Reopen SoundFX after setup.",
                    "SoundFX Studio", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                ViewModel.Save();
                UpdateDisplay("Starting setup…", "");
                candidate.InstallAfterExit(staged);
                staged = null;
                await RunExitResetAsync(false);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Trace.WriteLine(ex);
            DiscardUpdate();
            UpdateDisplay(request.IsCancellationRequested && canceledByUser ? "Canceled" : "Update unavailable", "Retry");
        }
        finally { operation = null; canceledByUser = false; }
    }

    private bool canceledByUser;
    private void AutoUpdate_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.Settings.CheckAtStartup = AutoUpdate.IsChecked == true;
        ViewModel.Save();
    }
}
