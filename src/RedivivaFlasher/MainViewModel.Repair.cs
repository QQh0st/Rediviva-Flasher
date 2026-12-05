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
/// The "It didn't boot" wizard. One step is on screen at a time. The symptom
/// decides which later steps exist, and <see cref="RepairPlan"/> decides what
/// may be written. This class does not choose those rules.
/// </summary>
public sealed partial class MainViewModel
{
    private enum RepairStep
    {
        Card,
        Symptom,
        Handheld,
        Panel,
        Memory,
        Confirm,
        Done
    }

    private enum MovePick
    {
        None,
        Ddr4,
        Ddr3,
        NotSure
    }

    private readonly List<BootloaderReference> _seenBootloaders = [];
    private DeviceCatalog? _catalog;
    private bool _closed;
    private RepairStep _repairStep = RepairStep.Card;
    private RepairSymptom? _repairSymptom;
    private int _readGeneration;
    private string _repairImagePath = "";
    private byte[]? _repairBootloader;
    private MemoryKind? _repairMemory;
    private MovePick _movePick = MovePick.None;
    private bool _offerDdr3;
    private bool _offerDdr4;
    private string _repairStatus = "";
    private string _repairResult = "";
    private string _repairNothing = "";
    private string _readoutBootloader = "";
    private string _readoutOverlay = "";
    private string _readoutDtb = "";
    private string _repairDiskMessage = "";
    private string _repairCardNote = "";
    private bool _repairCardOk;
    private bool _repairCardFailed;
    private bool _repairCardPending;
    private bool _repairHasBootloaderDirectory;
    private string? _repairDetectedName;
    private CardState? _repairState;
    private bool _repairLargeConfirmed;
    private string? _repairPathDiskId;
    private DiskChoice? _repairDisk;
    private DeviceModel? _repairModel;
    private PanelVariant? _repairPanel;
    private PanelVariant? _nowPanelVariant;
    private string _nowHandheld = WizardText.RepairUnknown;
    private string _nowPanel = WizardText.RepairUnknown;
    private string _nowMemory = WizardText.RepairUnknown;
    private bool _updatingRepairModel;

    public ObservableCollection<DiskChoice> RepairDisks { get; } = [];

    public ObservableCollection<RepairPanelChoice> RepairPanels { get; } = [];

    public ObservableCollection<RepairCompareRow> RepairRows { get; } = [];

    /// <summary>The window sets this to the file dialog for a bootloader file.</summary>
    public Func<Task<string?>>? PickRepairImage { get; set; }

    public bool IsRepairCardStep => _repairStep == RepairStep.Card;
    public bool IsRepairSymptomStep => _repairStep == RepairStep.Symptom;
    public bool IsRepairHandheldStep => _repairStep == RepairStep.Handheld;
    public bool IsRepairPanelStep => _repairStep == RepairStep.Panel;
    public bool IsRepairMemoryStep => _repairStep == RepairStep.Memory;
    public bool IsRepairConfirmStep => _repairStep == RepairStep.Confirm;
    public bool IsRepairDoneStep => _repairStep == RepairStep.Done;

    public bool ShowRepairBack =>
        !IsWriting && _repairStep is not RepairStep.Card and not RepairStep.Done;

    public bool ShowRepairNext =>
        !IsWriting && _repairStep is RepairStep.Card or RepairStep.Symptom or RepairStep.Handheld or RepairStep.Panel or RepairStep.Memory;

    public bool ShowRepairRefresh => IsRepairCardStep && !IsWriting;
    public bool ShowRepairChooseFile => ShowRepairFileFallback && !IsWriting;
    public bool ShowRepairApply => IsRepairConfirmStep && !IsWriting;
    public bool ShowRepairStartOver => IsRepairDoneStep && !IsWriting;
    public bool ShowRepairDoNotRemove => IsWriting && IsRepairConfirmStep;

    public bool IsRepairNoPower
    {
        get => _repairSymptom == RepairSymptom.NoPower;
        set
        {
            if (value)
            {
                ChooseRepairSymptom(RepairSymptom.NoPower);
            }
        }
    }

    public bool IsRepairScreen
    {
        get => _repairSymptom == RepairSymptom.BadScreen;
        set
        {
            if (value)
            {
                ChooseRepairSymptom(RepairSymptom.BadScreen);
            }
        }
    }

    public bool IsRepairButtons
    {
        get => _repairSymptom == RepairSymptom.WrongButtons;
        set
        {
            if (value)
            {
                ChooseRepairSymptom(RepairSymptom.WrongButtons);
            }
        }
    }

    public bool IsRepairMove
    {
        get => _repairSymptom == RepairSymptom.Move;
        set
        {
            if (value)
            {
                ChooseRepairSymptom(RepairSymptom.Move);
            }
        }
    }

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
            OnChanged();
            OnChanged(nameof(RepairLargeConfirmed));
            OnChanged(nameof(ShowRepairLarge));
            if (value is not null)
            {
                if (_repairPathDiskId is not null
                    && !string.Equals(_repairPathDiskId, value.Disk.Id, StringComparison.Ordinal))
                {
                    ClearRepairPath();
                }

                _repairPathDiskId = value.Disk.Id;
            }

            RepairTouch();
            _ = ReadRepairCardAsync();
        }
    }

    public bool ShowRepairLarge => IsRepairConfirmStep && _repairDisk?.Disk.NeedsLargeDiskConfirmation == true;

    public bool RepairLargeConfirmed
    {
        get => _repairLargeConfirmed;
        set
        {
            if (SetField(ref _repairLargeConfirmed, value))
            {
                RepairApplyCommand.RaiseCanExecute();
            }
        }
    }

    public string RepairCardNote
    {
        get => _repairCardNote;
        private set => SetField(ref _repairCardNote, value);
    }

    public bool RepairCardPending
    {
        get => _repairCardPending;
        private set => SetField(ref _repairCardPending, value);
    }

    public bool RepairCardFailed
    {
        get => _repairCardFailed;
        private set => SetField(ref _repairCardFailed, value);
    }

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

    public string ReadoutHandheld
    {
        get => _nowHandheld;
        private set => SetField(ref _nowHandheld, value);
    }

    public string ReadoutPanel
    {
        get => _nowPanel;
        private set => SetField(ref _nowPanel, value);
    }

    public string ReadoutMemory
    {
        get => _nowMemory;
        private set => SetField(ref _nowMemory, value);
    }

    public bool ShowRepairReadout => _repairCardOk && ReadoutBootloader.Length > 0;

    public DeviceModel? RepairSelectedModel
    {
        get => _repairModel;
        set
        {
            if (_updatingRepairModel && value is null)
            {
                return;
            }

            if (ReferenceEquals(_repairModel, value))
            {
                return;
            }

            _repairModel = value;
            RebuildRepairPanels(value);
            OnChanged();
            RepairTouch();
        }
    }

    public string RepairPanelWarning => _repairPanel?.Warning ?? "";

    public string RepairHandheldHeading =>
        _repairSymptom == RepairSymptom.Move ? WizardText.RepairMoveHeading : WizardText.ModelHeading;

    public string RepairHandheldBody => _repairSymptom switch
    {
        RepairSymptom.Move => WizardText.RepairMoveBody,
        RepairSymptom.BadScreen or RepairSymptom.WrongButtons => WizardText.RepairScreenBody,
        _ => ""
    };

    public bool ShowRepairPairNote => IsRepairHandheldStep && _repairSymptom == RepairSymptom.WrongButtons;

    public bool ShowRepairNoPower => IsRepairMemoryStep && _repairSymptom == RepairSymptom.NoPower;

    public bool ShowRepairMove => IsRepairMemoryStep && _repairSymptom == RepairSymptom.Move;

    public string RepairMemoryHeading =>
        _repairSymptom == RepairSymptom.Move ? WizardText.RepairMemoryChoice : WizardText.RepairSwitchHeading;

    public string RepairMemoryBody
    {
        get
        {
            if (_repairSymptom != RepairSymptom.NoPower)
            {
                return "";
            }

            var offer = RepairGate.Offer(_repairDetectedName);
            if (offer.Preselected is not null && _repairMemory is MemoryKind target)
            {
                return WizardText.RepairOfferKnown(MemoryNow(), MemoryWord(target));
            }

            return WizardText.RepairOfferUnknown;
        }
    }

    public bool ShowRepairDdr3Offer => _offerDdr3;

    public bool ShowRepairDdr4Offer => _offerDdr4;

    /// <summary>Both memory types, when the card's memory could not be read. A known card has no radio.</summary>
    public bool ShowRepairOfferChoice => ShowRepairNoPower && _offerDdr3 && _offerDdr4;

    public bool RepairOfferIsDdr3
    {
        get => _repairMemory == MemoryKind.Ddr3;
        set
        {
            if (value && _repairMemory != MemoryKind.Ddr3)
            {
                _repairMemory = MemoryKind.Ddr3;
                ClearChosenBootloader();
                RepairTouch();
            }
        }
    }

    public bool RepairOfferIsDdr4
    {
        get => _repairMemory == MemoryKind.Ddr4;
        set
        {
            if (value && _repairMemory != MemoryKind.Ddr4)
            {
                _repairMemory = MemoryKind.Ddr4;
                ClearChosenBootloader();
                RepairTouch();
            }
        }
    }

    public bool MoveMemoryIsDdr4
    {
        get => _movePick == MovePick.Ddr4;
        set
        {
            if (value)
            {
                ChooseMove(MovePick.Ddr4);
            }
        }
    }

    public bool MoveMemoryIsDdr3
    {
        get => _movePick == MovePick.Ddr3;
        set
        {
            if (value)
            {
                ChooseMove(MovePick.Ddr3);
            }
        }
    }

    public bool MoveMemoryIsNotSure
    {
        get => _movePick == MovePick.NotSure;
        set
        {
            if (value)
            {
                ChooseMove(MovePick.NotSure);
            }
        }
    }

    public bool ShowRepairFileFallback
    {
        get
        {
            if (!IsRepairMemoryStep || _repairHasBootloaderDirectory || _repairSymptom is not RepairSymptom symptom)
            {
                return false;
            }

            if (!RepairChoice.ChangesMemory(symptom))
            {
                return false;
            }

            MemoryKind? resolved = ResolvedMemory();
            return resolved is not null && RepairSwitch.MemoryDiffers(resolved, _repairDetectedName);
        }
    }

    public string RepairImagePath
    {
        get => _repairImagePath;
        private set => SetField(ref _repairImagePath, value);
    }

    public string RepairNothing
    {
        get => _repairNothing;
        private set
        {
            if (SetField(ref _repairNothing, value))
            {
                OnChanged(nameof(HasRepairNothing));
            }
        }
    }

    public bool HasRepairNothing => RepairNothing.Length > 0;

    public string RepairStatus
    {
        get => _repairStatus;
        private set
        {
            if (SetField(ref _repairStatus, value))
            {
                OnChanged(nameof(HasRepairStatus));
            }
        }
    }

    public bool HasRepairStatus => RepairStatus.Length > 0;

    public string RepairResult
    {
        get => _repairResult;
        private set => SetField(ref _repairResult, value);
    }

    public bool ShowRepairSummary => _repairDisk is not null;

    public string RepairSummaryCard => _repairDisk?.Disk.ChoiceSummary ?? "";

    public bool ShowRepairSummaryFix => _repairSymptom is not null;

    public string RepairSummaryFix => _repairSymptom switch
    {
        RepairSymptom.NoPower => WizardText.RepairSummaryNoPower,
        RepairSymptom.BadScreen => WizardText.RepairSummaryScreen,
        RepairSymptom.WrongButtons => WizardText.RepairSummaryButtons,
        RepairSymptom.Move => WizardText.RepairSummaryMove,
        null => "",
        _ => throw new ArgumentOutOfRangeException(nameof(_repairSymptom), _repairSymptom, "Unhandled symptom."),
    };

    public bool ShowRepairSummaryHandheld =>
        _repairModel is not null && _repairSymptom is RepairSymptom symptom && RepairChoice.ChangesScreen(symptom);

    public string RepairSummaryHandheld => _repairModel?.DisplayName ?? "";

    public bool ShowRepairSummaryPanel =>
        ShowRepairSummaryHandheld && _repairModel is { Panels.Count: > 1 } && _repairPanel is not null;

    public string RepairSummaryPanel => _repairPanel?.DisplayName ?? "";

    public bool ShowRepairSummaryMemory =>
        _repairSymptom == RepairSymptom.NoPower && _repairMemory is not null
        || _repairSymptom == RepairSymptom.Move && _movePick != MovePick.None;

    public string RepairSummaryMemory
    {
        get
        {
            if (_repairSymptom == RepairSymptom.Move && _movePick == MovePick.NotSure)
            {
                return WizardText.RepairNotSure;
            }

            var (memory, _) = ChosenMemory();
            return memory is MemoryKind kind ? MemoryWord(kind) : "";
        }
    }

    private bool RepairModelHasOnePanel => _repairModel is { Panels.Count: 1 };

    private void ChooseRepairSymptom(RepairSymptom symptom)
    {
        bool unsure = _movePick == MovePick.NotSure;
        var current = new RepairSelection(
            _repairSymptom,
            _repairModel?.Id,
            _repairPanel?.Id,
            unsure ? null : _repairMemory,
            unsure);
        var next = RepairSelection.Choose(current, symptom);
        if (next == current)
        {
            return;
        }

        _repairSymptom = next.Symptom;
        _repairModel = null;
        _repairPanel = null;
        _repairMemory = next.Memory;
        _movePick = MovePick.None;
        RepairPanels.Clear();
        _updatingRepairModel = true;
        OnChanged(nameof(RepairSelectedModel));
        _updatingRepairModel = false;
        OnChanged(nameof(RepairPanelWarning));
        ClearChosenBootloader();
        RepairStatus = "";
        RepairTouch();
    }

    private void ChooseMove(MovePick pick)
    {
        if (_movePick == pick)
        {
            return;
        }

        var previous = ResolvedMemory();
        _movePick = pick;
        if (ResolvedMemory() != previous)
        {
            ClearChosenBootloader();
        }

        RepairTouch();
    }

    private void RepairNext()
    {
        if (!CanRepairNext())
        {
            return;
        }

        switch (_repairStep)
        {
            case RepairStep.Card:
                SetRepairStep(RepairStep.Symptom);
                break;
            case RepairStep.Symptom when _repairSymptom == RepairSymptom.NoPower:
                PrepareNoPowerOffer();
                SetRepairStep(RepairStep.Memory);
                break;
            case RepairStep.Symptom:
                SetRepairStep(RepairStep.Handheld);
                if (_repairModel is null)
                {
                    PreselectRepairModel();
                }

                break;
            case RepairStep.Handheld when RepairModelHasOnePanel:
                _repairPanel ??= _repairModel!.Panels[0];
                LeaveScreen();
                break;
            case RepairStep.Handheld:
                SetRepairStep(RepairStep.Panel);
                break;
            case RepairStep.Panel:
                LeaveScreen();
                break;
            case RepairStep.Memory:
                SetRepairStep(RepairStep.Confirm);
                RebuildRows();
                break;
            case RepairStep.Confirm:
            case RepairStep.Done:
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(_repairStep), _repairStep, "Unhandled step.");
        }
    }

    private void LeaveScreen()
    {
        if (_repairSymptom == RepairSymptom.Move)
        {
            PrepareMoveMemory();
            SetRepairStep(RepairStep.Memory);
            return;
        }

        SetRepairStep(RepairStep.Confirm);
        RebuildRows();
    }

    private void RepairBack()
    {
        if (!CanRepairBack())
        {
            return;
        }

        switch (_repairStep)
        {
            case RepairStep.Symptom:
                SetRepairStep(RepairStep.Card);
                RefreshRepairDisks();
                break;
            case RepairStep.Handheld:
                SetRepairStep(RepairStep.Symptom);
                break;
            case RepairStep.Panel:
                SetRepairStep(RepairStep.Handheld);
                break;
            case RepairStep.Memory when _repairSymptom == RepairSymptom.NoPower:
                SetRepairStep(RepairStep.Symptom);
                break;
            case RepairStep.Memory:
                BackFromScreen();
                break;
            case RepairStep.Confirm when _repairSymptom is RepairSymptom.NoPower or RepairSymptom.Move:
                SetRepairStep(RepairStep.Memory);
                break;
            case RepairStep.Confirm:
                BackFromScreen();
                break;
            case RepairStep.Card:
            case RepairStep.Done:
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(_repairStep), _repairStep, "Unhandled step.");
        }
    }

    private void BackFromScreen()
    {
        SetRepairStep(RepairModelHasOnePanel ? RepairStep.Handheld : RepairStep.Panel);
    }

    private bool CanRepairNext()
    {
        if (IsWriting)
        {
            return false;
        }

        return _repairStep switch
        {
            RepairStep.Card => _repairCardOk && _repairDisk is not null,
            RepairStep.Symptom => _repairSymptom is not null,
            RepairStep.Handheld => _repairModel is not null,
            RepairStep.Panel => _repairPanel is not null,
            RepairStep.Memory => MemoryStepReady(),
            RepairStep.Confirm => false,
            RepairStep.Done => false,
            _ => throw new ArgumentOutOfRangeException(nameof(_repairStep), _repairStep, "Unhandled step."),
        };
    }

    private bool CanRepairBack() => ShowRepairBack;

    private bool MemoryStepReady()
    {
        var (memory, unsure) = ChosenMemory();
        if (memory is null && !unsure)
        {
            return false;
        }

        if (!ShowRepairFileFallback)
        {
            return true;
        }

        return _repairBootloader is not null;
    }

    private bool CanRepairApply()
    {
        if (IsWriting || !IsRepairConfirmStep || !WritesAllowed || _repairDisk is null)
        {
            return false;
        }

        if (_repairDisk.Disk.NeedsLargeDiskConfirmation && !_repairLargeConfirmed)
        {
            return false;
        }

        var writes = CurrentWrites();
        if (!writes.Any)
        {
            return false;
        }

        return writes.Memory is null || _repairHasBootloaderDirectory || _repairBootloader is not null;
    }

    private bool CanChooseRepairImage() => !IsWriting && ShowRepairFileFallback;

    private void PrepareNoPowerOffer()
    {
        var offer = RepairGate.Offer(_repairDetectedName);
        _offerDdr3 = offer.Choices.Contains(MemoryKind.Ddr3);
        _offerDdr4 = offer.Choices.Contains(MemoryKind.Ddr4);
        var previous = _repairMemory;
        if (_repairMemory is null || !offer.Choices.Contains(_repairMemory.Value))
        {
            _repairMemory = offer.Preselected;
        }

        if (_repairMemory != previous)
        {
            ClearChosenBootloader();
        }
    }

    private void PrepareMoveMemory()
    {
        if (_movePick == MovePick.None)
        {
            _movePick = MovePick.Ddr4;
        }
    }

    private void PreselectRepairModel()
    {
        if (_catalog is null || _repairState is null)
        {
            return;
        }

        var model = RepairChoice.PreselectedModel(_catalog, _repairState.MatchedDtbFiles);
        if (model is null)
        {
            return;
        }

        RepairSelectedModel = model;
        var keep = model;
        Dispatcher.UIThread.Post(() =>
        {
            if (_closed || _repairModel is not null)
            {
                return;
            }

            RepairSelectedModel = keep;
        });
    }

    private void RebuildRepairPanels(DeviceModel? model)
    {
        RepairPanels.Clear();
        _repairPanel = null;
        if (model is null)
        {
            OnChanged(nameof(RepairPanelWarning));
            return;
        }

        PanelVariant? preferred = null;
        if (_repairState is not null)
        {
            preferred = RepairChoice.PreselectedPanel(model, _repairState.MatchedDtbFiles);
        }

        if (preferred is null && model.Panels.Count == 1)
        {
            preferred = model.Panels[0];
        }

        foreach (var panel in model.Panels)
        {
            var choice = new RepairPanelChoice(this, panel);
            RepairPanels.Add(choice);
            if (ReferenceEquals(panel, preferred))
            {
                choice.SetSelected(true);
                _repairPanel = panel;
            }
        }

        OnChanged(nameof(RepairPanelWarning));
    }

    internal void SelectRepairPanel(RepairPanelChoice choice)
    {
        foreach (var item in RepairPanels)
        {
            if (!ReferenceEquals(item, choice))
            {
                item.SetSelected(false);
            }
        }

        _repairPanel = choice.Panel;
        OnChanged(nameof(RepairPanelWarning));
        RepairTouch();
    }

    private MemoryKind? ResolvedMemory()
    {
        var (memory, unsure) = ChosenMemory();
        return unsure ? MemoryKind.Ddr4 : memory;
    }

    private void ClearChosenBootloader()
    {
        _repairBootloader = null;
        RepairImagePath = "";
    }

    private (MemoryKind? Memory, bool Unsure) ChosenMemory()
    {
        if (_repairSymptom == RepairSymptom.Move)
        {
            return _movePick switch
            {
                MovePick.Ddr4 => (MemoryKind.Ddr4, false),
                MovePick.Ddr3 => (MemoryKind.Ddr3, false),
                MovePick.NotSure => (null, true),
                MovePick.None => (null, false),
                _ => throw new ArgumentOutOfRangeException(nameof(_movePick), _movePick, "Unhandled memory choice."),
            };
        }

        return (_repairMemory, false);
    }

    private RepairWrites CurrentWrites()
    {
        if (_repairSymptom is not RepairSymptom symptom)
        {
            return new RepairWrites(null, null);
        }

        var (memory, unsure) = ChosenMemory();
        return RepairPlan.Resolve(
            symptom,
            memory,
            unsure,
            _repairPanel?.Dtb,
            _repairDetectedName,
            _repairState?.MatchedDtbFiles ?? []);
    }

    private void RebuildRows()
    {
        RepairRows.Clear();
        var writes = CurrentWrites();
        RepairRows.Add(CompareRow(WizardText.RepairRowHandheld, _nowHandheld, HandheldAfter(writes)));
        RepairRows.Add(CompareRow(WizardText.RepairRowPanel, _nowPanel, PanelAfter(writes)));
        RepairRows.Add(CompareRow(WizardText.RepairRowMemory, MemoryNow(), MemoryAfter(writes)));
        RepairNothing = writes.Any ? "" : WizardText.RepairNothing;
        RepairApplyCommand.RaiseCanExecute();
    }

    private static RepairCompareRow CompareRow(string label, string now, string? changedText)
    {
        bool changed = changedText is not null;
        return new RepairCompareRow(label, now, changedText ?? WizardText.RepairNotChanged, changed);
    }

    private string? HandheldAfter(RepairWrites writes)
    {
        if (writes.DtbFile is null || _repairModel is null
            || string.Equals(_repairModel.DisplayName, _nowHandheld, StringComparison.Ordinal))
        {
            return null;
        }

        return _repairModel.DisplayName;
    }

    private string? PanelAfter(RepairWrites writes)
    {
        if (writes.DtbFile is null)
        {
            return null;
        }

        if (_nowPanelVariant is not null
            && string.Equals(_nowPanelVariant.Dtb, writes.DtbFile, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return _repairPanel?.DisplayName ?? writes.DtbFile;
    }

    private static string? MemoryAfter(RepairWrites writes)
    {
        return writes.Memory is MemoryKind memory ? MemoryWord(memory) : null;
    }

    private string MemoryNow()
    {
        return ReadoutMemory;
    }

    private async Task RepairApplyAsync()
    {
        var writes = CurrentWrites();
        if (!CanRepairApply() || _repairDisk is null || !writes.Any)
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
        byte[]? bootloader = writes.Memory is not null && !_repairHasBootloaderDirectory ? _repairBootloader : null;
        if (bootloader is not null && writes.Memory is MemoryKind memory)
        {
            AddSeen(ImageBootloader.KindName(memory), bootloader);
        }

        IsWriting = true;
        RepairStatus = "";
        try
        {
            await Task.Run(() =>
            {
                using var session = _backend.OpenForWrite(disk, authorization);
                using var card = CardSession.Open(session.Stream);
                RepairPlan.Apply(card, writes, bootloader);
            }).ConfigureAwait(true);

            RepairResult = Describe(writes);
            SetRepairStep(RepairStep.Done);
        }
        catch (CardException ex)
        {
            RepairStatus = FormatRepairFailure(ex, writes);
        }
        catch (Exception ex)
        {
            RepairStatus = StepFailure.Format(RepairStepName(writes), ex);
        }
        finally
        {
            IsWriting = false;
        }
    }

    private string Describe(RepairWrites writes)
    {
        if (writes.Memory is MemoryKind memory && writes.DtbFile is not null)
        {
            return WizardText.RepairBothResult(MemoryWord(memory), ScreenPhrase());
        }

        if (writes.Memory is MemoryKind onlyMemory)
        {
            return WizardText.RepairMemoryResult(MemoryWord(onlyMemory));
        }

        return WizardText.RepairScreenResult(ScreenPhrase());
    }

    private string ScreenPhrase()
    {
        string model = _repairModel?.DisplayName ?? "";
        string panel = _repairPanel?.DisplayName ?? "";
        if (model.Length == 0)
        {
            return panel;
        }

        if (panel.Length == 0 || _repairModel is { Panels.Count: < 2 }
            || string.Equals(model, panel, StringComparison.Ordinal))
        {
            return model;
        }

        return model + ", " + panel;
    }

    private static string FormatRepairFailure(CardException ex, RepairWrites writes)
    {
        if (ex.Problem == CardProblem.DeviceTreeMismatch && writes.Memory is not null)
        {
            return "The memory was switched. " + ex.Message;
        }

        string detail = ex.Problem switch
        {
            CardProblem.NotARedivivaCard => WizardText.RepairNotRediviva,
            CardProblem.DeviceTreeMissing when writes.DtbFile is not null => WizardText.MissingTree(writes.DtbFile),
            CardProblem.DeviceTreeMissing => ex.Message,
            CardProblem.BootEntryMissing => ex.Message,
            CardProblem.BootloaderTooLarge => ex.Message,
            CardProblem.BootloaderMissing => ex.Message,
            CardProblem.BootloaderMismatch => ex.Message,
            CardProblem.OverlayMismatch => ex.Message,
            CardProblem.DeviceTreeMismatch => ex.Message,
            _ => ex.Message,
        };
        return RepairStepName(writes) + ". " + detail;
    }

    private static string RepairStepName(RepairWrites writes)
    {
        if (writes.Memory is not null && writes.DtbFile is not null)
        {
            return "Setting the memory and the screen";
        }

        return writes.Memory is not null ? "Switching memory" : "Copying dtb.img";
    }

    private void RepairStartOver()
    {
        _repairBootloader = null;
        RepairImagePath = "";
        RepairResult = "";
        _repairLargeConfirmed = false;
        OnChanged(nameof(RepairLargeConfirmed));
        ClearRepairPath();
        _repairDisk = null;
        OnChanged(nameof(RepairSelectedDisk));
        ClearReadout();
        SetRepairStep(RepairStep.Card);
        RefreshRepairDisks();
    }

    private void ClearRepairPath()
    {
        _repairSymptom = null;
        _repairModel = null;
        _repairPanel = null;
        _repairMemory = null;
        _movePick = MovePick.None;
        _offerDdr3 = false;
        _offerDdr4 = false;
        _repairPathDiskId = null;
        _repairBootloader = null;
        RepairImagePath = "";
        RepairResult = "";
        RepairNothing = "";
        RepairPanels.Clear();
        RepairRows.Clear();
        _updatingRepairModel = true;
        OnChanged(nameof(RepairSelectedModel));
        _updatingRepairModel = false;
        OnChanged(nameof(RepairPanelWarning));
    }

    private void SetRepairStep(RepairStep step)
    {
        _repairStep = step;
        RepairStatus = "";
        RepairTouch();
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

        RepairTouch();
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

        _repairCardOk = false;
        RepairCardFailed = false;
        RepairCardPending = true;
        RepairCardNote = WizardText.RepairReading;
        _repairHasBootloaderDirectory = false;
        var references = _seenBootloaders.ToArray();
        RepairTouch();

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

            ApplyRead(read.State, read.HasBootloaders);
        }
        catch (CardException)
        {
            if (_closed || generation != _readGeneration)
            {
                return;
            }

            FailRead(WizardText.RepairNotRediviva);
        }
        catch (Exception ex)
        {
            if (_closed || generation != _readGeneration)
            {
                return;
            }

            FailRead(StepFailure.Format("Reading the card", ex));
        }
    }

    private void ApplyRead(CardState state, bool hasBootloaders)
    {
        _repairHasBootloaderDirectory = hasBootloaders;
        _repairState = state;
        _repairDetectedName = state.BootloaderMatched ? state.BootloaderName : null;
        ReadoutBootloader = CardReadout.Bootloader(state);
        ReadoutOverlay = CardReadout.Overlay(state);
        ReadoutDtb = CardReadout.Dtb(state);
        _repairCardOk = true;
        RepairCardFailed = false;
        RepairCardPending = false;
        RepairCardNote = "";
        RememberCardIdentity();
        if (IsRepairMemoryStep && _repairSymptom == RepairSymptom.NoPower)
        {
            PrepareNoPowerOffer();
        }

        if (IsRepairConfirmStep)
        {
            RebuildRows();
        }

        RepairTouch();
    }

    private void FailRead(string message)
    {
        _repairCardOk = false;
        _repairState = null;
        _repairDetectedName = null;
        _repairHasBootloaderDirectory = false;
        ReadoutBootloader = "";
        ReadoutOverlay = "";
        ReadoutDtb = "";
        ReadoutHandheld = WizardText.RepairUnknown;
        ReadoutPanel = WizardText.RepairUnknown;
        ReadoutMemory = WizardText.RepairUnknown;
        _nowPanelVariant = null;
        RepairCardFailed = true;
        RepairCardPending = false;
        RepairCardNote = message;
        RepairTouch();
    }

    private void ClearReadout()
    {
        _repairHasBootloaderDirectory = false;
        _repairState = null;
        _repairDetectedName = null;
        _repairCardOk = false;
        RepairCardFailed = false;
        RepairCardPending = false;
        RepairCardNote = "";
        ReadoutHandheld = WizardText.RepairUnknown;
        ReadoutPanel = WizardText.RepairUnknown;
        ReadoutMemory = WizardText.RepairUnknown;
        _nowPanelVariant = null;
        ReadoutBootloader = "";
        ReadoutOverlay = "";
        ReadoutDtb = "";
    }

    private void RememberCardIdentity()
    {
        _nowPanelVariant = null;
        if (_repairState is null)
        {
            ReadoutHandheld = WizardText.RepairUnknown;
            ReadoutPanel = WizardText.RepairUnknown;
            ReadoutMemory = WizardText.RepairUnknown;
            return;
        }

        var facts = CardReadout.Facts(_catalog, _repairState);
        ReadoutHandheld = facts.Handheld;
        ReadoutPanel = facts.Panel;
        ReadoutMemory = facts.Memory;
        if (_catalog is null || _repairState.DtbImageMissing)
        {
            return;
        }

        var model = RepairChoice.PreselectedModel(_catalog, _repairState.MatchedDtbFiles);
        if (model is not null)
        {
            _nowPanelVariant = RepairChoice.PreselectedPanel(model, _repairState.MatchedDtbFiles);
        }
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
            RepairStatus = "";
        }
        catch (Exception ex)
        {
            _repairBootloader = null;
            RepairImagePath = "";
            RepairStatus = StepFailure.Format("Reading the bootloader", ex);
        }

        RepairTouch();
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

    private void RepairTouch()
    {
        OnChanged(nameof(IsRepairCardStep));
        OnChanged(nameof(IsRepairSymptomStep));
        OnChanged(nameof(IsRepairHandheldStep));
        OnChanged(nameof(IsRepairPanelStep));
        OnChanged(nameof(IsRepairMemoryStep));
        OnChanged(nameof(IsRepairConfirmStep));
        OnChanged(nameof(IsRepairDoneStep));
        OnChanged(nameof(ShowRepairBack));
        OnChanged(nameof(ShowRepairNext));
        OnChanged(nameof(ShowRepairRefresh));
        OnChanged(nameof(ShowRepairChooseFile));
        OnChanged(nameof(ShowRepairApply));
        OnChanged(nameof(ShowRepairStartOver));
        OnChanged(nameof(ShowRepairDoNotRemove));
        OnChanged(nameof(ShowRepairLarge));
        OnChanged(nameof(ShowRepairReadout));
        OnChanged(nameof(ShowRepairSummary));
        OnChanged(nameof(RepairSummaryCard));
        OnChanged(nameof(ShowRepairSummaryFix));
        OnChanged(nameof(RepairSummaryFix));
        OnChanged(nameof(ShowRepairOfferChoice));
        OnChanged(nameof(ReadoutHandheld));
        OnChanged(nameof(ReadoutPanel));
        OnChanged(nameof(ReadoutMemory));
        OnChanged(nameof(ShowRepairSummaryHandheld));
        OnChanged(nameof(RepairSummaryHandheld));
        OnChanged(nameof(ShowRepairSummaryPanel));
        OnChanged(nameof(RepairSummaryPanel));
        OnChanged(nameof(ShowRepairSummaryMemory));
        OnChanged(nameof(RepairSummaryMemory));
        OnChanged(nameof(IsRepairNoPower));
        OnChanged(nameof(IsRepairScreen));
        OnChanged(nameof(IsRepairButtons));
        OnChanged(nameof(IsRepairMove));
        OnChanged(nameof(ShowRepairNoPower));
        OnChanged(nameof(ShowRepairMove));
        OnChanged(nameof(ShowRepairPairNote));
        OnChanged(nameof(ShowRepairFileFallback));
        OnChanged(nameof(ShowRepairDdr3Offer));
        OnChanged(nameof(ShowRepairDdr4Offer));
        OnChanged(nameof(RepairOfferIsDdr3));
        OnChanged(nameof(RepairOfferIsDdr4));
        OnChanged(nameof(MoveMemoryIsDdr4));
        OnChanged(nameof(MoveMemoryIsDdr3));
        OnChanged(nameof(MoveMemoryIsNotSure));
        OnChanged(nameof(RepairHandheldHeading));
        OnChanged(nameof(RepairHandheldBody));
        OnChanged(nameof(RepairMemoryHeading));
        OnChanged(nameof(RepairMemoryBody));
        RepairNextCommand.RaiseCanExecute();
        RepairBackCommand.RaiseCanExecute();
        RepairApplyCommand.RaiseCanExecute();
        RepairStartOverCommand.RaiseCanExecute();
        RepairRefreshCommand.RaiseCanExecute();
        RepairChooseImageCommand.RaiseCanExecute();
    }
}

/// <summary>One panel radio on the repair wizard. A matching panel starts selected.</summary>
public sealed class RepairPanelChoice : Bindable
{
    private readonly MainViewModel _owner;
    private bool _isSelected;

    public RepairPanelChoice(MainViewModel owner, PanelVariant panel)
    {
        _owner = owner;
        Panel = panel;
    }

    public PanelVariant Panel { get; }

    public string DisplayName => Panel.DisplayName;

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
                _owner.SelectRepairPanel(this);
            }
        }
    }

    /// <summary>Sets the mark without telling the wizard, so a rebuild does not recurse.</summary>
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

/// <summary>One row of the confirm table. A changed row uses the standout color.</summary>
public sealed class RepairCompareRow
{
    public RepairCompareRow(string label, string now, string after, bool changed)
    {
        Label = label;
        Now = now;
        After = after;
        Changed = changed;
    }

    public string Label { get; }

    public string Now { get; }

    public string After { get; }

    public bool Changed { get; }

    public bool Unchanged => !Changed;
}
