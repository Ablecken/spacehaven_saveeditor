using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SpaceHavenEditor.Core;

namespace SpaceHavenEditor.App;

public sealed class BackupRow(Backup backup)
{
    public Backup Backup => backup;
    public string Created => backup.Created.ToString("g");
    public string? Note => backup.Path is null ? "Safe copy only" : backup.SafePath is null ? "No safe copy" : null;
    public string Size => $"{backup.Size / 1024.0 / 1024.0:0.0} MB";

    public string Reason => backup.Reason switch
    {
        BackupReason.Edit => "Before an edit",
        BackupReason.Restore => "Before a restore",
        _ => "Made by you",
    };
}

public sealed partial class BackupViewModel : ObservableObject
{
    private readonly SaveSlot _slot;
    private readonly BackupStore _store;
    private readonly Func<bool> _hasUnsavedChanges;
    private readonly Func<Task> _restored;

    public BackupViewModel(SaveSlot slot, BackupStore store, Func<bool> hasUnsavedChanges, Func<Task> restored)
    {
        _slot = slot;
        _store = store;
        _hasUnsavedChanges = hasUnsavedChanges;
        _restored = restored;
        Refresh();
    }

    /// <summary>Asks a question with the given name for "yes". The window supplies the dialog.</summary>
    public Func<string, string, Task<bool>> ConfirmAsync { get; set; } = (_, _) => Task.FromResult(true);

    public string Title => $"Backups of {_slot.Name}";

    /// <summary>Where the selected backup is, or else the save.</summary>
    public string Folder => Path.GetDirectoryName(Selected?.Backup is { } backup ? backup.Path ?? backup.SafePath : _slot.GameFile)!;

    public string About =>
        $"Each backup is the whole save, kept as a zip in the save's own folder. A safe copy goes in {BackupStore.DefaultSafeRoot}, where the game and Steam Cloud can't wipe it. Restoring one backs up the current save first.";

    public ObservableCollection<BackupRow> Backups { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RestoreCommand), nameof(DeleteCommand))]
    public partial BackupRow? Selected { get; set; }

    [ObservableProperty] public partial string? Status { get; set; }

    private bool HasSelection => Selected is not null;

    private void Refresh()
    {
        Backups.Clear();
        foreach (var backup in _store.List()) Backups.Add(new BackupRow(backup));
        Selected = Backups.FirstOrDefault();
    }

    [RelayCommand]
    private Task CreateAsync() => RunAsync("Backed up.", () => _store.Create(BackupReason.Manual));

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private async Task RestoreAsync()
    {
        var row = Selected!;
        var warning = _hasUnsavedChanges() ? " Your unsaved changes will be lost." : "";
        if (!await ConfirmAsync($"Put this save back to how it was on {row.Created}?{warning}", "Restore")) return;
        if (await RunAsync($"Restored the backup from {row.Created}.", () => _store.Restore(row.Backup))) await _restored();
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private async Task DeleteAsync()
    {
        var row = Selected!;
        if (!await ConfirmAsync($"Delete the backup from {row.Created}? This can't be undone.", "Delete")) return;
        await RunAsync("Deleted.", () => _store.Delete(row.Backup));
    }

    private async Task<bool> RunAsync(string done, Action work)
    {
        try
        {
            await Task.Run(work);
            Refresh();
            Status = done;
            return true;
        }
        catch (Exception e) when (MainViewModel.IsFileProblem(e))
        {
            Refresh();
            Status = $"That didn't work: {e.Message}";
            return false;
        }
    }
}
