using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SpaceHavenEditor.Core;

namespace SpaceHavenEditor.App;

public sealed partial class MainViewModel : ObservableObject
{
    private GameFolder? _folder;
    private GameLibrary? _library;
    private SaveFile? _save;
    private Settings _settings = null!;
    private bool _isRestoringSlot;
    private readonly Dictionary<Device, DeviceViewModel> _viewModels = [];

    /// <summary>Asks whether unsaved edits may be thrown away. The window supplies the dialog.</summary>
    public Func<Task<bool>> ConfirmDiscardAsync { get; set; } = () => Task.FromResult(true);

    public ObservableCollection<SaveSlot> Slots { get; } = [];
    public ObservableCollection<Ship> Ships { get; } = [];
    public ObservableCollection<DeviceViewModel> Devices { get; } = [];
    public ObservableCollection<CrewViewModel> Crew { get; } = [];

    [ObservableProperty] public partial SaveSlot? SelectedSlot { get; set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanTopUp))]
    public partial Ship? SelectedShip { get; set; }

    [ObservableProperty] public partial DeviceViewModel? SelectedDevice { get; set; }
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddCrewCommand))]
    public partial CrewViewModel? SelectedCrew { get; set; }

    [ObservableProperty] public partial BuildViewModel? Build { get; set; }
    [ObservableProperty] public partial RatingViewModel? Credits { get; set; }
    [ObservableProperty] public partial ParasitesViewModel? Parasites { get; set; }
    [ObservableProperty] public partial AlienWarning? Aliens { get; set; }
    [ObservableProperty] public partial string Filter { get; set; } = "";
    [ObservableProperty] public partial string Status { get; set; } = "Looking for Space Haven...";

    /// <summary>Something to know about this start, shown until the editor closes.</summary>
    [ObservableProperty] public partial string? Notice { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool HasChanges { get; set; }

    /// <summary>The game folder in the settings, unless there is none or the game isn't there any more.</summary>
    public GameFolder? PickedFolder => _settings.GameFolder is { } path && new GameFolder(path) is { IsValid: true } folder ? folder : null;

    public void LoadSettings()
    {
#if !DEBUG
        // A debug build runs from a build folder, which is no place to put someone's only copy.
        MoveOldFiles();
#endif
        _settings = Settings.Load(AppFolder.Path, out var problem);
        if (problem is not null) Notice = Notice is null ? problem : $"{Notice}\n{problem}";
    }

    /// <summary>Older versions kept their files in a hidden folder. Those belong next to the exe now.</summary>
    private void MoveOldFiles()
    {
        try
        {
            if (AppFolder.MoveFiles(AppFolder.OldPath, AppFolder.Path) > 0)
                Notice = $"Your settings and safe backups were moved from {AppFolder.OldPath} to {AppFolder.Path}";
        }
        catch (Exception e) when (IsFileProblem(e))
        {
            Notice = $"Some of your settings and safe backups are still in {AppFolder.OldPath}, because they couldn't be moved next to the editor: {e.Message}";
        }
    }

    /// <param name="remember">Open this folder on the next start too.</param>
    public async Task OpenFolderAsync(GameFolder? folder, bool remember = false)
    {
        if (folder is not { IsValid: true })
        {
            Status = "Couldn't find Space Haven. Use \"Game folder\" to pick the folder that contains spacehaven.jar.";
            return;
        }
        if (HasChanges && !await ConfirmDiscardAsync()) return;

        try
        {
            Status = "Reading item and device names from the game...";
            _library = await Task.Run(() => GameLibrary.Load(folder.Jar));
            _folder = folder;
            HasChanges = false;
            RefreshSlots(null);
            if (Slots.Count == 0) Status = "Space Haven is installed, but it has no saves yet.";
        }
        catch (Exception e) when (IsFileProblem(e))
        {
            Status = $"Couldn't read the game's files: {e.Message}";
            return;
        }

        if (!remember) return;
        try
        {
            _settings.GameFolder = folder.Path;
            _settings.Save();
        }
        catch (Exception e) when (IsFileProblem(e))
        {
            Status = $"This folder works, but it couldn't be remembered for next time: {e.Message}";
        }
    }

    private void RefreshSlots(string? gameFile)
    {
        Slots.Clear();
        foreach (var slot in _folder!.FindSaves()) Slots.Add(slot);
        SelectedSlot = Slots.FirstOrDefault(s => s.GameFile == gameFile) ?? Slots.FirstOrDefault();
    }

    async partial void OnSelectedSlotChanged(SaveSlot? oldValue, SaveSlot? newValue)
    {
        if (_isRestoringSlot || newValue is null) return;
        if (HasChanges && !await ConfirmDiscardAsync())
        {
            _isRestoringSlot = true;
            SelectedSlot = oldValue;
            _isRestoringSlot = false;
            return;
        }
        await LoadAsync(newValue);
    }

    private async Task<bool> LoadAsync(SaveSlot slot)
    {
        var (shipId, device) = (SelectedShip?.Id, SelectedDevice?.Device);
        var crewId = SelectedCrew?.Member.EntityId;
        try
        {
            var save = await Task.Run(() => SaveFile.Load(slot.GameFile, _library!));
            if (slot != SelectedSlot) return false;

            _save = save;
            HasChanges = false;
            SelectedShip = null;
            Ships.Clear();
            _viewModels.Clear();
            foreach (var ship in save.Ships.OrderByDescending(s => s.IsPlayers)) Ships.Add(ship);
            SelectedShip = Ships.FirstOrDefault(s => s.Id == shipId) ?? Ships.FirstOrDefault();
            SelectedDevice = Devices.FirstOrDefault(d => d.Device.Name == device?.Name && d.Device.Position == device.Position) ?? Devices.FirstOrDefault();
            Crew.Clear();
            foreach (var member in save.Crew) Crew.Add(new CrewViewModel(member, _library!, OnEdited));
            SelectedCrew = Crew.FirstOrDefault(c => c.Member.EntityId == crewId) ?? Crew.FirstOrDefault();
            Build = new BuildViewModel(save, Build?.SelectedShip?.Id, OnEdited);
            Credits = save.Credits is { } credits ? new RatingViewModel(credits, OnEdited) : null;
            Parasites = new ParasitesViewModel(save.Parasites, OnEdited);
            Aliens = AlienWarning.For(save.Aliens);
            Status = $"Opened {slot.Name}.";
            return true;
        }
        catch (Exception e) when (IsFileProblem(e))
        {
            Status = $"Couldn't open {slot.Name}: {e.Message}";
            return false;
        }
    }

    partial void OnSelectedShipChanged(Ship? value) => ShowDevices();

    partial void OnFilterChanged(string value) => ShowDevices();

    private void ShowDevices()
    {
        var selected = SelectedDevice;
        Devices.Clear();
        foreach (var device in SelectedShip?.Devices ?? [])
        {
            if (!_viewModels.TryGetValue(device, out var model))
                _viewModels[device] = model = new DeviceViewModel(device, _library!, OnEdited);
            if (model.Matches(Filter)) Devices.Add(model);
        }
        SelectedDevice = selected is not null && Devices.Contains(selected) ? selected : Devices.FirstOrDefault();
    }

    public void SelectDevice(Device device)
    {
        if (Devices.All(d => d.Device != device)) Filter = "";
        SelectedDevice = Devices.FirstOrDefault(d => d.Device == device);
    }

    private bool CanAddCrew => SelectedCrew is { CanBeCopied: true };

    [RelayCommand(CanExecute = nameof(CanAddCrew))]
    private void AddCrew()
    {
        if (_save is not { } save || SelectedCrew is not { } basedOn) return;
        if (save.AddCrew(basedOn.Member) is not { } member)
        {
            Status = "There's nobody on board one of your ships for a new person to stand next to. Get someone on board in the game, save there and try again.";
            return;
        }
        var added = new CrewViewModel(member, _library!, OnEdited);
        Crew.Add(added);
        SelectedCrew = added;
        OnEdited();
        Status = $"{member.FullName} joins {member.ShipName} with what {basedOn.FullName} can do and carries. Click Save changes to keep them.";
    }

    [RelayCommand]
    private void RemoveNewCrew(CrewViewModel person)
    {
        _save?.RemoveNewCrew(person.Member);
        var index = Crew.IndexOf(person);
        Crew.Remove(person);
        SelectedCrew = Crew[Math.Max(index - 1, 0)];
        OnEdited();
        Status = $"{person.FullName} won't be added.";
    }

    private void OnEdited() => HasChanges = _save?.HasChanges == true;

    [RelayCommand(CanExecute = nameof(HasChanges))]
    private async Task SaveAsync()
    {
        if (_save is not { } save || SelectedSlot is not { } slot) return;
        try
        {
            var backup = await Task.Run(() => save.Save(Backups(slot)));
            HasChanges = false;
            if (!await LoadAsync(slot)) return;
            Status = IsGameRunning()
                ? "Saved. Space Haven is running, so load this save from its menu to see the change. Saving in the game first would overwrite it."
                : "Saved. The previous version is under Backups.";
            if (backup.SafePath is null) Status += $" It only has the copy next to the save, because the one in {BackupStore.DefaultSafeRoot} couldn't be made.";
        }
        catch (Exception e) when (IsFileProblem(e))
        {
            Status = $"Not saved: {e.Message}";
        }
    }

    [RelayCommand]
    private async Task ReloadAsync()
    {
        if (_folder is null || (HasChanges && !await ConfirmDiscardAsync())) return;
        HasChanges = false;
        RefreshSlots(SelectedSlot?.GameFile);
    }

    public BackupViewModel? CreateBackupManager() => SelectedSlot is { } slot
        ? new BackupViewModel(slot, Backups(slot), () => HasChanges, async () =>
        {
            HasChanges = false;
            if (await LoadAsync(slot)) Status = $"Restored a backup of {slot.Name}.";
        })
        : null;

    private static BackupStore Backups(SaveSlot slot) => new(slot.GameFile, BackupStore.DefaultSafeRoot);

    public bool CanTopUp => SelectedShip?.GeneralStorages.Any() == true;

    public TopUpViewModel? CreateTopUp() => CanTopUp && SelectedShip is { } ship ? new TopUpViewModel(ship, _library!, _settings, ShowBulkEdit) : null;

    /// <summary>Items can go to any other general storage on the same ship, or on one of the player's.</summary>
    public MoveViewModel? CreateMove(ContainerViewModel source)
    {
        if (_save is not { } save || SelectedShip is not { } here) return null;
        var targets =
            from ship in save.Ships.OrderByDescending(s => s == here)
            where ship == here || ship.IsPlayers
            from device in ship.Devices
            from container in device.Containers
            where container.CanAddItems && container != source.Container
            select new MoveTarget(container, ship == here ? device.Label : $"{device.Label} on {ship.Name}");
        return new MoveViewModel(source.Container, SelectedDevice?.Label ?? "", targets.ToList(), ShowBulkEdit);
    }

    private void ShowBulkEdit(string result)
    {
        foreach (var device in _viewModels.Values) device.Refresh();
        OnEdited();
        Status = HasChanges ? $"{result} Click Save changes to keep it." : result;
    }

    private static bool IsGameRunning() => Process.GetProcessesByName("spacehaven").Length > 0;

    internal static bool IsFileProblem(Exception e) =>
        e is IOException or UnauthorizedAccessException or InvalidDataException or System.Xml.XmlException;
}
