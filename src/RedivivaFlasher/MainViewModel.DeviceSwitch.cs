// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using System.Collections.ObjectModel;
using Avalonia.Threading;
using RedivivaFlasher.Core;
using RedivivaFlasher.Core.Devices;
using RedivivaFlasher.Core.Disk;
using RedivivaFlasher.Core.Imaging;

namespace RedivivaFlasher;

public sealed partial class MainViewModel
{
    private readonly List<string> _matchedDtbFiles = [];
    private ScreenDevice? _switchDevice;
    private MemoryKind? _switchMemory;
    private string? _switchDtbFile;
    private bool _switchReady;
    private bool _switchReading;
    private bool _updatingSwitch;
    private string _switchButton = "";
    private string _switchNote = "";
    private string _switchStatus = "";

    public ObservableCollection<ScreenDevice> SwitchDevices { get; } = [];

    public ObservableCollection<SwitchPanelChoice> SwitchPanels { get; } = [];

    public bool ShowDeviceSwitch => _switchReady;

    public bool ShowSwitchPanels => SwitchPanels.Count > 0;

    /// <summary>
    /// The on-card bootloader folder is missing and the picked memory differs.
    /// The no-power symptom already shows this chooser, so it is not repeated there.
    /// </summary>
    public bool ShowSwitchImageFallback =>
        _switchReady
        && !_repairHasBootloaderDirectory
        && RepairSwitch.MemoryDiffers(_switchMemory, _repairDetectedName)
        && !ShowRepairImageFallback;

    public bool SwitchIsDdr3
    {
        get => _switchMemory == MemoryKind.Ddr3;
        set
        {
            if (value)
            {
                ChooseSwitchMemory(MemoryKind.Ddr3);
            }
        }
    }

    public bool SwitchIsDdr4
    {
        get => _switchMemory == MemoryKind.Ddr4;
        set
        {
            if (value)
            {
                ChooseSwitchMemory(MemoryKind.Ddr4);
            }
        }
    }

    public ScreenDevice? SwitchSelectedDevice
    {
        get => _switchDevice;
        set
        {
            if (_updatingSwitch && value is null)
            {
                return;
            }

            if (ReferenceEquals(_switchDevice, value))
            {
                return;
            }

            _switchDevice = value;
            OnChanged();
            RebuildSwitchPanels(value);
            UpdateSwitchOffer();
        }
    }

    public string SwitchButton
    {
        get => _switchButton;
        private set => SetField(ref _switchButton, value);
    }

    public string SwitchNote
    {
        get => _switchNote;
        private set
        {
            if (SetField(ref _switchNote, value))
            {
                OnChanged(nameof(HasSwitchNote));
            }
        }
    }

    public bool HasSwitchNote => SwitchNote.Length > 0;

    public string SwitchStatus
    {
        get => _switchStatus;
        private set => SetField(ref _switchStatus, value);
    }

    private void ChooseSwitchMemory(MemoryKind memory)
    {
        if (_switchMemory == memory)
        {
            return;
        }

        _switchMemory = memory;
        OnChanged(nameof(SwitchIsDdr3));
        OnChanged(nameof(SwitchIsDdr4));
        UpdateSwitchOffer();
    }

    /// <summary>The read has started. Keep the choices on screen, but do not apply them.</summary>
    private void PauseDeviceSwitch()
    {
        _switchReading = true;
        SwitchCommand.RaiseCanExecute();
    }

    private void LoadDeviceSwitch(CardState state)
    {
        _matchedDtbFiles.Clear();
        _matchedDtbFiles.AddRange(state.MatchedDtbFiles);
        _switchMemory = DetectedMemory(state);
        OnChanged(nameof(SwitchIsDdr3));
        OnChanged(nameof(SwitchIsDdr4));

        _updatingSwitch = true;
        SwitchDevices.Clear();
        SwitchPanels.Clear();
        _switchDevice = null;
        _switchDtbFile = null;
        foreach (var device in ScreenChoices.FromFiles(state.DeviceTreeFiles, _catalog))
        {
            SwitchDevices.Add(device);
        }

        _updatingSwitch = false;
        OnChanged(nameof(SwitchSelectedDevice));

        _switchReady = true;
        _switchReading = false;
        OnChanged(nameof(ShowDeviceSwitch));

        var match = FindMatchedDevice();
        if (match is null)
        {
            UpdateSwitchOffer();
            return;
        }

        SwitchSelectedDevice = match;
        var keep = match;
        Dispatcher.UIThread.Post(() =>
        {
            if (_closed || !SwitchDevices.Contains(keep) || _switchDevice is not null)
            {
                return;
            }

            SwitchSelectedDevice = keep;
        });
    }

    private void HideDeviceSwitch()
    {
        _switchReady = false;
        _switchReading = false;
        _switchMemory = null;
        _switchDtbFile = null;
        _matchedDtbFiles.Clear();
        _updatingSwitch = true;
        SwitchDevices.Clear();
        SwitchPanels.Clear();
        _switchDevice = null;
        _updatingSwitch = false;
        SwitchNote = "";
        SwitchButton = "";
        OnChanged(nameof(ShowDeviceSwitch));
        OnChanged(nameof(SwitchSelectedDevice));
        OnChanged(nameof(SwitchIsDdr3));
        OnChanged(nameof(SwitchIsDdr4));
        OnChanged(nameof(ShowSwitchPanels));
        OnChanged(nameof(ShowSwitchImageFallback));
        SwitchCommand.RaiseCanExecute();
    }

    private ScreenDevice? FindMatchedDevice()
    {
        foreach (var device in SwitchDevices)
        {
            foreach (var panel in device.Panels)
            {
                if (IsMatchedFile(panel.DtbFileName))
                {
                    return device;
                }
            }
        }

        return null;
    }

    private void RebuildSwitchPanels(ScreenDevice? device)
    {
        SwitchPanels.Clear();
        _switchDtbFile = null;
        if (device is null)
        {
            OnChanged(nameof(ShowSwitchPanels));
            return;
        }

        SwitchPanelChoice? preferred = null;
        SwitchPanelChoice? first = null;
        foreach (var panel in device.Panels)
        {
            var choice = new SwitchPanelChoice(this, panel);
            SwitchPanels.Add(choice);
            first ??= choice;
            if (preferred is null && IsMatchedFile(panel.DtbFileName))
            {
                preferred = choice;
            }
        }

        var pick = preferred ?? first;
        if (pick is not null)
        {
            pick.SetSelected(true);
            _switchDtbFile = pick.DtbFileName;
        }

        OnChanged(nameof(ShowSwitchPanels));
    }

    internal void SelectSwitchPanel(SwitchPanelChoice choice)
    {
        foreach (var item in SwitchPanels)
        {
            if (!ReferenceEquals(item, choice))
            {
                item.SetSelected(false);
            }
        }

        _switchDtbFile = choice.DtbFileName;
        UpdateSwitchOffer();
    }

    private bool IsMatchedFile(string fileName)
    {
        foreach (var name in _matchedDtbFiles)
        {
            if (string.Equals(name, fileName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static MemoryKind? DetectedMemory(CardState state)
    {
        if (!state.BootloaderMatched || state.BootloaderName is null)
        {
            return null;
        }

        if (state.BootloaderName == ImageBootloader.KindName(MemoryKind.Ddr3))
        {
            return MemoryKind.Ddr3;
        }

        if (state.BootloaderName == ImageBootloader.KindName(MemoryKind.Ddr4))
        {
            return MemoryKind.Ddr4;
        }

        return null;
    }

    private void UpdateSwitchOffer()
    {
        bool memoryDiffers = RepairSwitch.MemoryDiffers(_switchMemory, _repairDetectedName);
        bool screenDiffers = RepairSwitch.ScreenDiffers(_switchDtbFile, _matchedDtbFiles);
        SwitchNote = RepairSwitch.UnchangedNote(
            _switchReady && _repairDisk is not null,
            memoryDiffers,
            screenDiffers,
            _switchMemory is not null,
            !string.IsNullOrEmpty(_switchDtbFile)) ?? "";

        string name = _repairDisk?.Disk.Name ?? "";
        string size = _repairDisk?.Disk.SizeText ?? "";
        if (memoryDiffers && screenDiffers && _switchMemory is not null)
        {
            SwitchButton = WizardText.SetMemoryAndScreen(MemoryWord(_switchMemory.Value), ScreenLabel(), name, size);
        }
        else if (memoryDiffers)
        {
            SwitchButton = WizardText.SwitchMemory(name, size);
        }
        else if (screenDiffers)
        {
            SwitchButton = WizardText.CopyScreen(ScreenLabel(), name, size);
        }
        else
        {
            SwitchButton = WizardText.SetCard(name, size);
        }

        OnChanged(nameof(ShowSwitchPanels));
        OnChanged(nameof(ShowSwitchImageFallback));
        SwitchCommand.RaiseCanExecute();
        RepairChooseImageCommand.RaiseCanExecute();
    }

    private string ScreenLabel()
    {
        string device = _switchDevice?.DisplayName ?? "";
        string panel = "";
        foreach (var choice in SwitchPanels)
        {
            if (string.Equals(choice.DtbFileName, _switchDtbFile, StringComparison.OrdinalIgnoreCase))
            {
                panel = choice.DisplayName;
                break;
            }
        }

        if (device.Length == 0)
        {
            return panel.Length == 0 ? _switchDtbFile ?? "" : panel;
        }

        if (panel.Length == 0 || string.Equals(device, panel, StringComparison.Ordinal))
        {
            return device;
        }

        return device + ", " + panel;
    }

    private static string MemoryWord(MemoryKind memory)
    {
        if (memory == MemoryKind.Ddr3)
        {
            return WizardText.MemoryDdr3;
        }

        return WizardText.MemoryDdr4;
    }

    private bool CanSwitch()
    {
        if (IsWriting || _switchReading || !WritesAllowed || !_switchReady || _repairDisk is null)
        {
            return false;
        }

        if (_repairDisk.Disk.NeedsLargeDiskConfirmation && !_repairLargeConfirmed)
        {
            return false;
        }

        bool memoryDiffers = RepairSwitch.MemoryDiffers(_switchMemory, _repairDetectedName);
        bool screenDiffers = RepairSwitch.ScreenDiffers(_switchDtbFile, _matchedDtbFiles);
        if (memoryDiffers && !_repairHasBootloaderDirectory && _repairBootloader is null)
        {
            return false;
        }

        return RepairSwitch.CanApply(diskSelected: true, memoryDiffers, screenDiffers);
    }

    private async Task SwitchAsync()
    {
        if (_repairDisk is null || !CanSwitch())
        {
            return;
        }

        bool memoryDiffers = RepairSwitch.MemoryDiffers(_switchMemory, _repairDetectedName);
        bool screenDiffers = RepairSwitch.ScreenDiffers(_switchDtbFile, _matchedDtbFiles);
        if ((!memoryDiffers && !screenDiffers) || (_switchMemory is null && memoryDiffers))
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
        var memory = _switchMemory;
        string? dtb = screenDiffers ? _switchDtbFile : null;
        byte[]? bootloader = _repairBootloader;
        IsWriting = true;
        SwitchStatus = "";

        try
        {
            await Task.Run(() =>
            {
                using var session = _backend.OpenForWrite(disk, authorization);
                using var card = CardSession.Open(session.Stream);
                if (memoryDiffers)
                {
                    ApplyChosenMemory(card, memory!.Value, bootloader);
                }

                if (dtb is not null)
                {
                    card.CopyDtb(dtb);
                }
            }).ConfigureAwait(true);

            SwitchStatus = memoryDiffers && dtb is not null
                ? WizardText.SwitchBothDone
                : memoryDiffers
                    ? WizardText.RepairMemoryDone
                    : WizardText.SwitchScreenDone;
        }
        catch (CardException ex)
        {
            SwitchStatus = FormatSwitchFailure(ex, memoryDiffers, dtb);
        }
        catch (Exception ex)
        {
            SwitchStatus = StepFailure.Format(SwitchStep(memoryDiffers, dtb is not null), ex);
        }
        finally
        {
            IsWriting = false;
        }

        await ReadRepairCardAsync().ConfigureAwait(true);
    }

    private static string FormatSwitchFailure(CardException ex, bool changeMemory, string? dtb)
    {
        if (ex.Problem == CardProblem.DeviceTreeMismatch && changeMemory)
        {
            return "The memory was switched. " + ex.Message;
        }

        string detail = ex.Problem switch
        {
            CardProblem.NotARedivivaCard => WizardText.RepairNotRediviva,
            CardProblem.DeviceTreeMissing when dtb is not null => WizardText.MissingTree(dtb),
            _ => ex.Message
        };
        return SwitchStep(changeMemory, dtb is not null) + ". " + detail;
    }

    private static string SwitchStep(bool changeMemory, bool changeScreen)
    {
        if (changeMemory && changeScreen)
        {
            return "Setting the memory and the screen";
        }

        return changeMemory ? "Switching memory" : "Copying dtb.img";
    }
}

/// <summary>One panel radio on the repair tab. The matching panel starts selected.</summary>
public sealed class SwitchPanelChoice : Bindable
{
    private readonly MainViewModel _owner;
    private bool _isSelected;

    public SwitchPanelChoice(MainViewModel owner, ScreenPanel panel)
    {
        _owner = owner;
        Panel = panel;
    }

    public ScreenPanel Panel { get; }

    public string DisplayName => Panel.DisplayName;

    public string DtbFileName => Panel.DtbFileName;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
            {
                return;
            }

            _isSelected = value;
            OnChanged();
            if (value)
            {
                _owner.SelectSwitchPanel(this);
            }
        }
    }

    /// <summary>Sets the mark without telling the repair tab, so a rebuild does not recurse.</summary>
    public void SetSelected(bool selected)
    {
        if (_isSelected == selected)
        {
            return;
        }

        _isSelected = selected;
        OnChanged(nameof(IsSelected));
    }
}
