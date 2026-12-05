// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using System.Collections.ObjectModel;
using Avalonia.Threading;
using RedivivaFlasher.Core;
using RedivivaFlasher.Core.Devices;
using RedivivaFlasher.Core.Disk;
using RedivivaFlasher.Core.Imaging;

namespace RedivivaFlasher;

/// <summary>
/// The "It didn't boot" tab. It changes the bootloader, the overlay line,
/// dtb.img, or the memory and the screen together. It does not write the image again.
/// </summary>
internal enum RepairSymptom
{
    None,
    NoPower,
    BadScreen,
    WrongButtons
}

public sealed partial class MainViewModel
{
    private readonly List<BootloaderReference> _seenBootloaders = [];
    private DeviceCatalog? _catalog;
    private bool _closed;
    private RepairSymptom _symptom = RepairSymptom.None;
    private int _readGeneration;
    private string _repairImagePath = "";
    private bool _repairNeedsKind;
    private byte[]? _repairBootloader;
    private MemoryKind? _repairMemory;
    private string? _repairDtb;
    private string _repairButton = "";
    private string _repairExplanation = "";
    private string _repairStatus = "";
    private string _readoutBootloader = "";
    private string _readoutOverlay = "";
    private string _readoutDtb = "";
    private string _repairDiskMessage = "";
    private bool _repairHasBootloaderDirectory;
    private bool _repairReadFinished;
    private string? _repairDetectedName;
    private bool _repairLargeConfirmed;
    private DiskChoice? _repairDisk;

    public ObservableCollection<DiskChoice> RepairDisks { get; } = [];

    public ObservableCollection<DeviceModel> RepairTargets { get; } = [];

    public bool IsSymptomNoPower
    {
        get => _symptom == RepairSymptom.NoPower;
        set
        {
            if (value)
            {
                ChooseSymptom(RepairSymptom.NoPower);
            }
        }
    }

    public bool IsSymptomScreen
    {
        get => _symptom == RepairSymptom.BadScreen;
        set
        {
            if (value)
            {
                ChooseSymptom(RepairSymptom.BadScreen);
            }
        }
    }

    public bool IsSymptomButtons
    {
        get => _symptom == RepairSymptom.WrongButtons;
        set
        {
            if (value)
            {
                ChooseSymptom(RepairSymptom.WrongButtons);
            }
        }
    }

    public string RepairExplanation
    {
        get => _repairExplanation;
        private set => SetField(ref _repairExplanation, value);
    }

    public bool ShowRepairMemoryChoice =>
        _symptom == RepairSymptom.NoPower && _repairHasBootloaderDirectory;

    public bool ShowRepairImageFallback =>
        _symptom == RepairSymptom.NoPower && _repairReadFinished && !_repairHasBootloaderDirectory;

    public bool ShowRepairAsk => ShowRepairImageFallback && _repairNeedsKind;

    public bool ShowRepairPanelNote => _symptom == RepairSymptom.BadScreen && ModelWarning.Length > 0;

    public bool ShowOnePanelRepair =>
        _symptom == RepairSymptom.BadScreen && _selectedModel is not null && _selectedModel.Panels.Count < 2;

    public bool ShowRepairTargets => _symptom == RepairSymptom.WrongButtons;

    public bool ShowUnpaired =>
        _symptom == RepairSymptom.WrongButtons && _selectedModel is not null && string.IsNullOrEmpty(_selectedModel.PairWith);

    public bool ShowRepairConfirm => _repairDisk is not null;

    public bool ShowRepairButton => ShowRepairConfirm && _symptom != RepairSymptom.None && !ShowOnePanelRepair;

    public string RepairImagePath
    {
        get => _repairImagePath;
        private set => SetField(ref _repairImagePath, value);
    }

    public bool RepairImageIsDdr3
    {
        get => _repairMemory == MemoryKind.Ddr3 && !_repairNeedsKind;
        set
        {
            if (value)
            {
                NameRepairImage(MemoryKind.Ddr3);
            }
        }
    }

    public bool RepairImageIsDdr4
    {
        get => _repairMemory == MemoryKind.Ddr4 && !_repairNeedsKind;
        set
        {
            if (value)
            {
                NameRepairImage(MemoryKind.Ddr4);
            }
        }
    }

    public DeviceModel? RepairSelectedTarget
    {
        get => _repairTarget;
        set
        {
            // Rebuilding the list clears the selection. Ignore that, or the
            // choice the user just made disappears.
            if (_updatingRepair && value is null)
            {
                return;
            }

            if (ReferenceEquals(_repairTarget, value))
            {
                return;
            }

            _repairTarget = value;
            OnChanged();
            UpdateRepairOffer();
        }
    }

    private DeviceModel? _repairTarget;
    private bool _updatingRepair;

    public string ReadoutBootloader
    {
        get => _readoutBootloader;
        private set => SetField(ref _readoutBootloader, value);
    }

    public string ReadoutOverlay
    {
        get => _readoutOverlay;
        private set => SetField(ref _readoutOverlay, value);
    }

    public string ReadoutDtb
    {
        get => _readoutDtb;
        private set => SetField(ref _readoutDtb, value);
    }

    public bool HasReadout => ReadoutBootloader.Length > 0;

    public string RepairDiskMessage
    {
        get => _repairDiskMessage;
        private set
        {
            if (SetField(ref _repairDiskMessage, value))
            {
                OnChanged(nameof(HasRepairDiskMessage));
            }
        }
    }

    public bool HasRepairDiskMessage => RepairDiskMessage.Length > 0;

    public DiskChoice? RepairSelectedDisk
    {
        get => _repairDisk;
        set
        {
            if (ReferenceEquals(_repairDisk, value))
            {
                return;
            }

            _repairDisk = value;
            _repairLargeConfirmed = false;
            SwitchStatus = "";
            OnChanged();
            OnChanged(nameof(RepairLargeConfirmed));
            OnChanged(nameof(ShowRepairLarge));
            OnChanged(nameof(RepairConfirmName));
            OnChanged(nameof(RepairConfirmSize));
            OnChanged(nameof(RepairConfirmPath));
            UpdateRepairOffer();
            _ = ReadRepairCardAsync();
        }
    }

    public string RepairConfirmName => _repairDisk?.Disk.Name ?? "";

    public string RepairConfirmSize => _repairDisk?.Disk.SizeText ?? "";

    public string RepairConfirmPath => _repairDisk?.Disk.Id ?? "";

    public bool ShowRepairLarge => _repairDisk?.Disk.NeedsLargeDiskConfirmation == true;

    public bool RepairLargeConfirmed
    {
        get => _repairLargeConfirmed;
        set
        {
            if (SetField(ref _repairLargeConfirmed, value))
            {
                RepairCommand.RaiseCanExecute();
                SwitchCommand.RaiseCanExecute();
            }
        }
    }

    public string RepairButton
    {
        get => _repairButton;
        private set => SetField(ref _repairButton, value);
    }

    public string RepairStatus
    {
        get => _repairStatus;
        private set => SetField(ref _repairStatus, value);
    }

    private void ChooseSymptom(RepairSymptom symptom)
    {
        _symptom = symptom;
        OnChanged(nameof(IsSymptomNoPower));
        OnChanged(nameof(IsSymptomScreen));
        OnChanged(nameof(IsSymptomButtons));
        RepairExplanation = symptom switch
        {
            RepairSymptom.NoPower => WizardText.SymptomNoPowerBody,
            RepairSymptom.BadScreen => WizardText.SymptomScreenBody,
            RepairSymptom.WrongButtons => WizardText.SymptomButtonsBody,
            _ => ""
        };
        UpdateRepairOffer();
    }

    private void UpdateRepairOffer()
    {
        if (_updatingRepair)
        {
            return;
        }

        _updatingRepair = true;
        _repairDtb = null;
        RepairButton = "";
        RepairTargets.Clear();
        string name = _repairDisk?.Disk.Name ?? "";
        string size = _repairDisk?.Disk.SizeText ?? "";

        if (_symptom == RepairSymptom.NoPower)
        {
            RepairButton = WizardText.SwitchMemory(name, size);
        }
        else if (_symptom == RepairSymptom.BadScreen && _selectedModel is not null)
        {
            string panelId = _selectedPanel?.Id ?? "original";
            var other = RepairChoice.OtherPanel(_selectedModel, panelId);
            if (other is not null)
            {
                _repairDtb = other.Dtb;
                RepairButton = WizardText.CopyPanel(other.DisplayName, name, size);
            }
        }
        else if (_symptom == RepairSymptom.WrongButtons && _selectedModel is not null && _catalog is not null)
        {
            var partner = _catalog.Partner(_selectedModel);
            if (partner is not null)
            {
                RepairTargets.Add(partner);
                _repairTarget = partner;
                OnChanged(nameof(RepairSelectedTarget));
                var panel = RepairChoice.MatchFamily(partner, _selectedPanel?.Id ?? "original");
                _repairDtb = panel.Dtb;
                RepairButton = WizardText.CopyModel(partner.DisplayName, name, size);
            }
            else
            {
                foreach (var model in Models)
                {
                    if (!ReferenceEquals(model, _selectedModel))
                    {
                        RepairTargets.Add(model);
                    }
                }

                if (_repairTarget is not null && !ReferenceEquals(_repairTarget, _selectedModel))
                {
                    var panel = RepairChoice.MatchFamily(_repairTarget, _selectedPanel?.Id ?? "original");
                    _repairDtb = panel.Dtb;
                    RepairButton = WizardText.CopyModel(_repairTarget.DisplayName, name, size);
                }
                else
                {
                    _repairTarget = null;
                    OnChanged(nameof(RepairSelectedTarget));
                }
            }
        }

        OnChanged(nameof(ShowRepairMemoryChoice));
        OnChanged(nameof(ShowRepairImageFallback));
        OnChanged(nameof(ShowRepairAsk));
        OnChanged(nameof(ShowRepairPanelNote));
        OnChanged(nameof(ShowOnePanelRepair));
        OnChanged(nameof(ShowRepairTargets));
        OnChanged(nameof(ShowUnpaired));
        OnChanged(nameof(ShowRepairConfirm));
        OnChanged(nameof(ShowRepairButton));
        var keep = _repairTarget;
        _updatingRepair = false;
        if (keep is not null)
        {
            // Push the selection again after the list has thrown it away.
            Dispatcher.UIThread.Post(() =>
            {
                if (!ReferenceEquals(_repairTarget, keep) || !RepairTargets.Contains(keep))
                {
                    return;
                }

                _repairTarget = null;
                OnChanged(nameof(RepairSelectedTarget));
                _repairTarget = keep;
                OnChanged(nameof(RepairSelectedTarget));
            });
        }

        RepairChooseImageCommand.RaiseCanExecute();
        RepairCommand.RaiseCanExecute();
    }

    private async Task ChooseRepairImageAsync()
    {
        if (PickRepairImage is null)
        {
            return;
        }

        string? path = await PickRepairImage().ConfigureAwait(true);
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        try
        {
            var bytes = await Task.Run(() => ImageBootloader.Read(path)).ConfigureAwait(true);
            _repairBootloader = bytes;
            RepairImagePath = path;
            // The file name does not say which bootloader this is. The user does.
            _repairNeedsKind = true;
            _repairMemory = null;
        }
        catch (Exception ex)
        {
            RepairStatus = StepFailure.Format("Reading the image", ex);
            return;
        }

        OnChanged(nameof(ShowRepairAsk));
        OnChanged(nameof(RepairImageIsDdr3));
        OnChanged(nameof(RepairImageIsDdr4));
        RepairCommand.RaiseCanExecute();
        SwitchCommand.RaiseCanExecute();
    }

    private void NameRepairImage(MemoryKind kind)
    {
        // The on-card path has no image file loaded. The radio still has to
        // stick, or "Switch the memory" stays disabled after a click.
        if (_repairBootloader is not null)
        {
            AddSeen(ImageBootloader.KindName(kind), _repairBootloader);
        }

        _repairMemory = kind;
        _repairNeedsKind = false;
        OnChanged(nameof(RepairImageIsDdr3));
        OnChanged(nameof(RepairImageIsDdr4));
        OnChanged(nameof(ShowRepairAsk));
        NoteIfAlreadyApplied(fromChoice: true);
        RepairCommand.RaiseCanExecute();
        if (_repairBootloader is not null)
        {
            _ = ReadRepairCardAsync();
        }
    }

    private void NoteIfAlreadyApplied(bool fromChoice)
    {
        if (_symptom != RepairSymptom.NoPower || _repairMemory is null)
        {
            return;
        }

        string? note = RepairGate.AlreadyApplied(_repairMemory.Value, _repairDetectedName);
        if (fromChoice)
        {
            RepairStatus = note ?? "";
            return;
        }

        if (note is not null && RepairStatus.Length == 0)
        {
            RepairStatus = note;
        }
        else if (note is null && IsAlreadyApplied(RepairStatus))
        {
            RepairStatus = "";
        }
    }

    private static bool IsAlreadyApplied(string status)
    {
        return status == RepairGate.AlreadyApplied(MemoryKind.Ddr3, "DDR3")
            || status == RepairGate.AlreadyApplied(MemoryKind.Ddr4, "DDR4");
    }

    private async Task RememberSeenAsync(string path)
    {
        try
        {
            // The published image is a DDR4 build. The bytes at 8 KiB stay DDR4
            // when the wizard later writes the DDR3 bootloader from the card.
            var bytes = await Task.Run(() => ImageBootloader.Read(path)).ConfigureAwait(true);
            if (_closed)
            {
                return;
            }

            AddSeen(ImageBootloader.KindName(ImageBootloader.PublishedImageKind), bytes);
            if (_repairDisk is not null)
            {
                await ReadRepairCardAsync().ConfigureAwait(true);
            }
        }
        catch (Exception)
        {
            // A file that is not an image yet is reported when the user flashes it.
        }
    }

    private void AddSeen(string name, byte[] bytes)
    {
        _seenBootloaders.RemoveAll(item => item.Name == name);
        _seenBootloaders.Add(new BootloaderReference(name, bytes));
    }

    private void RefreshRepairDisks()
    {
        var previous = _repairDisk;
        RepairDisks.Clear();
        _repairDisk = null;
        OnChanged(nameof(RepairSelectedDisk));
        try
        {
            foreach (var disk in _backend.ListDisks())
            {
                RepairDisks.Add(new DiskChoice(disk));
            }

            if (previous is not null)
            {
                foreach (var row in RepairDisks)
                {
                    if (string.Equals(row.Disk.Id, previous.Disk.Id, StringComparison.Ordinal))
                    {
                        RepairSelectedDisk = row;
                        break;
                    }
                }
            }

            RepairDiskMessage = RepairDisks.Count == 0 ? WizardText.NoDisks : "";
            if (_repairDisk is null)
            {
                ClearReadout();
            }
        }
        catch (Exception ex)
        {
            RepairDiskMessage = StepFailure.Format("Listing disks", ex);
        }

        UpdateRepairOffer();
    }

    private async Task ReadRepairCardAsync()
    {
        var disk = _repairDisk?.Disk;
        int generation = ++_readGeneration;
        if (disk is null)
        {
            ClearReadout();
            return;
        }

        var references = _seenBootloaders.ToArray();
        _repairHasBootloaderDirectory = false;
        _repairReadFinished = false;
        _repairDetectedName = null;
        PauseDeviceSwitch();

        try
        {
            var read = await Task.Run(() =>
            {
                using var session = _backend.OpenForRead(disk);
                using var card = CardSession.Open(session.Stream);
                return (State: card.Inspect(references), HasBootloaders: card.HasBootloaderDirectory());
            }).ConfigureAwait(true);
            if (_closed || generation != _readGeneration)
            {
                return;
            }

            _repairHasBootloaderDirectory = read.HasBootloaders;
            _repairReadFinished = true;
            var state = read.State;
            _repairDetectedName = state.BootloaderMatched ? state.BootloaderName : null;
            ReadoutBootloader = CardReadout.Bootloader(state);
            ReadoutOverlay = CardReadout.Overlay(state);
            ReadoutDtb = CardReadout.Dtb(state);
            OnChanged(nameof(HasReadout));
            OnChanged(nameof(ShowRepairMemoryChoice));
            OnChanged(nameof(ShowRepairImageFallback));
            NoteIfAlreadyApplied(fromChoice: false);
            RepairCommand.RaiseCanExecute();
            LoadDeviceSwitch(state);
        }
        catch (CardException)
        {
            if (_closed || generation != _readGeneration)
            {
                return;
            }

            ReadoutBootloader = WizardText.RepairNotRediviva;
            ReadoutOverlay = "";
            ReadoutDtb = "";
            OnChanged(nameof(HasReadout));
            HideDeviceSwitch();
            NoteIfAlreadyApplied(fromChoice: false);
        }
        catch (Exception ex)
        {
            if (_closed || generation != _readGeneration)
            {
                return;
            }

            ReadoutBootloader = StepFailure.Format("Reading the card", ex);
            ReadoutOverlay = "";
            ReadoutDtb = "";
            OnChanged(nameof(HasReadout));
            HideDeviceSwitch();
            NoteIfAlreadyApplied(fromChoice: false);
        }
    }

    private void ClearReadout()
    {
        _repairHasBootloaderDirectory = false;
        _repairReadFinished = false;
        _repairDetectedName = null;
        if (IsAlreadyApplied(RepairStatus))
        {
            RepairStatus = "";
        }

        ReadoutBootloader = "";
        ReadoutOverlay = "";
        ReadoutDtb = "";
        OnChanged(nameof(HasReadout));
        OnChanged(nameof(ShowRepairMemoryChoice));
        OnChanged(nameof(ShowRepairImageFallback));
        HideDeviceSwitch();
        SwitchStatus = "";
    }

    private bool CanRepair()
    {
        if (IsWriting || !WritesAllowed || _repairDisk is null || _symptom == RepairSymptom.None)
        {
            return false;
        }

        if (_repairDisk.Disk.NeedsLargeDiskConfirmation && !_repairLargeConfirmed)
        {
            return false;
        }

        return _symptom switch
        {
            RepairSymptom.NoPower => RepairGate.CanSwitchMemory(
                diskSelected: _repairDisk is not null,
                memorySelected: _repairMemory is not null,
                match: _repairMemory is null
                    ? CardMemoryMatch.Unmatched
                    : RepairGate.Match(_repairMemory.Value, _repairDetectedName)),
            RepairSymptom.BadScreen => _repairDtb is not null && !ShowOnePanelRepair,
            RepairSymptom.WrongButtons => _repairDtb is not null,
            _ => false
        };
    }

    private async Task RepairAsync()
    {
        if (!CanRepair() || _repairDisk is null || _repairMemory is null && _symptom == RepairSymptom.NoPower)
        {
            return;
        }

        var disk = _repairDisk.Disk;
        var authorization = new WriteAuthorization
        {
            DiskId = disk.Id,
            TypedName = "",
            LargeDiskConfirmed = _repairLargeConfirmed,
            RequirePhrase = false
        };
        var symptom = _symptom;
        byte[]? bootloader = _repairBootloader;
        var memory = _repairMemory ?? MemoryKind.Ddr4;
        var dtb = _repairDtb;
        IsWriting = true;
        RepairStatus = "";

        try
        {
            await Task.Run(() =>
            {
                using var session = _backend.OpenForWrite(disk, authorization);
                using var card = CardSession.Open(session.Stream);
                if (symptom == RepairSymptom.NoPower)
                {
                    ApplyChosenMemory(card, memory, bootloader);
                    return;
                }

                if (dtb is null)
                {
                    throw new InvalidOperationException("Choose the model or panel first.");
                }

                card.CopyDtb(dtb);
            }).ConfigureAwait(true);

            RepairStatus = symptom switch
            {
                RepairSymptom.NoPower => WizardText.RepairMemoryDone,
                RepairSymptom.BadScreen => WizardText.RepairPanelDone,
                _ => WizardText.RepairModelDone
            };
        }
        catch (CardException ex)
        {
            string detail = ex.Problem == CardProblem.NotARedivivaCard
                ? WizardText.RepairNotRediviva
                : ex.Problem == CardProblem.DeviceTreeMissing && dtb is not null
                    ? WizardText.MissingTree(dtb)
                    : ex.Message;
            RepairStatus = RepairStep(symptom) + ". " + detail;
        }
        catch (Exception ex)
        {
            RepairStatus = StepFailure.Format(RepairStep(symptom), ex);
        }
        finally
        {
            IsWriting = false;
        }

        await ReadRepairCardAsync().ConfigureAwait(true);
    }

    private bool CanChooseRepairImage()
    {
        return !IsWriting && (IsSymptomNoPower || ShowSwitchImageFallback);
    }

    /// <summary>
    /// The memory half of a repair. A card with a bootloader folder is switched
    /// from those files. An older card uses the bootloader file the user named.
    /// dtb.img is not touched.
    /// </summary>
    private static void ApplyChosenMemory(CardSession card, MemoryKind memory, byte[]? bootloader)
    {
        if (!card.HasBootEntry())
        {
            throw new CardException(
                CardProblem.BootEntryMissing,
                "The boot partition has no extlinux/extlinux.conf.");
        }

        if (card.HasBootloaderDirectory())
        {
            card.ApplyMemory(memory);
            return;
        }

        if (bootloader is null)
        {
            throw new CardException(
                CardProblem.BootloaderMissing,
                WizardText.RepairNoBootloaderFolder);
        }

        card.WriteBootloader(bootloader);
        card.SetOverlay(memory == MemoryKind.Ddr3);
        card.VerifyMemory(memory, bootloader);
    }

    private static string RepairStep(RepairSymptom symptom)
    {
        return symptom == RepairSymptom.NoPower ? "Switching memory" : "Applying boot files";
    }

    /// <summary>The window sets this to the file dialog for a bootloader file.</summary>
    public Func<Task<string?>>? PickRepairImage { get; set; }
}
