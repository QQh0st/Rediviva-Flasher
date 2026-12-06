// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Threading;
using RedivivaFlasher.Core;
using RedivivaFlasher.Core.Devices;
using RedivivaFlasher.Core.Disk;
using RedivivaFlasher.Core.Imaging;

namespace RedivivaFlasher;

/// <summary>
/// The flash wizard. Screen text lives in <see cref="WizardText"/>, which follows docs/DESIGN.md.
/// This class decides which step is on screen and calls the core library to write a card.
/// </summary>
public sealed partial class MainViewModel : Bindable, IDisposable
{
    private readonly IDiskBackend _backend;
    private FlashStep _step = FlashStep.Model;
    private DeviceModel? _selectedModel;
    private PanelVariant? _selectedPanel;
    private bool _memoryChosen;
    private MemoryKind _memory;
    private string _imagePath = "";
    private DiskChoice? _selectedDisk;
    private string _typedName = "";
    private bool _largeConfirmed;
    private bool _flashFailed;
    private bool _verifyDone;
    private bool _verifyOk;
    private bool _applySucceeded;
    private bool _isWriting;
    private long _bytesWritten;
    private double _progressPercent;
    private bool _progressIndeterminate;
    private readonly WriteMeter _meter = new();
    private readonly System.Diagnostics.Stopwatch _writeClock = new();
    private string _speedText = "";
    private string _flashStatus = "";
    private string _verifyStatus = "";
    private string _verifySha = "";
    private string _applyError = "";
    private bool _showApplyError;
    private string _catalogError = "";
    private string _diskMessage = "";
    private string _imageNotice = "";
    private bool _showImageNotice;
    private long _imageLength;
    private string _imageHash = "";
    private IDiskWriteSession? _session;
    private WriteAuthorization? _authorization;
    private DiskInfo? _openedDisk;
    public MainViewModel(IDiskBackend backend, bool elevated)
    {
        _backend = backend;
        IsElevated = elevated;

        NextCommand = new RelayCommand(GoNext, CanGoNext);
        BackCommand = new RelayCommand(GoBack, CanGoBack);
        RefreshCommand = new RelayCommand(RefreshDisks, () => IsCardStep && !IsWriting);
        ChooseImageCommand = new AsyncRelayCommand(ChooseImageAsync, () => IsImageStep && !IsWriting);
        EraseCommand = new AsyncRelayCommand(EraseAsync, CanErase);
        ApplyCommand = new AsyncRelayCommand(ApplyAsync, CanApply);
        StartOverCommand = new RelayCommand(StartOver, () => IsDoneStep && !IsWriting);
        RepairRefreshCommand = new RelayCommand(RefreshRepairDisks, () => IsRepairCardStep && !IsWriting);
        RepairChooseImageCommand = new AsyncRelayCommand(ChooseRepairImageAsync, CanChooseRepairImage);
        RepairNextCommand = new RelayCommand(RepairNext, CanRepairNext);
        RepairBackCommand = new RelayCommand(RepairBack, CanRepairBack);
        RepairApplyCommand = new AsyncRelayCommand(RepairApplyAsync, CanRepairApply);
        RepairStartOverCommand = new RelayCommand(RepairStartOver, () => IsRepairDoneStep && !IsWriting);
        OpenGuideCommand = new RelayCommand(() => OpenUrl?.Invoke(WizardText.GuideUrl));
        OpenRepairGuideCommand = new RelayCommand(() => OpenUrl?.Invoke(WizardText.GuideRepairUrl));

        LoadCatalog();
        RefreshRepairDisks();
    }

    /// <summary>The window sets this to the file dialog. Null means the user cancelled.</summary>
    public Func<Task<string?>>? PickImage { get; set; }

    /// <summary>The window sets this to open a guide URL in the default browser.</summary>
    public Action<string>? OpenUrl { get; set; }

    public bool IsElevated { get; }

    public bool ShowAdminBanner => !IsElevated;

    public bool WritesAllowed => IsElevated && _backend.IsSupported;

    /// <summary>False while a card is locked, so the other tab cannot open it too.</summary>
    public bool RepairTabEnabled => _session is null && !IsWriting;

    public RelayCommand NextCommand { get; }
    public RelayCommand BackCommand { get; }
    public RelayCommand RefreshCommand { get; }
    public AsyncRelayCommand ChooseImageCommand { get; }
    public AsyncRelayCommand EraseCommand { get; }
    public AsyncRelayCommand ApplyCommand { get; }
    public RelayCommand StartOverCommand { get; }
    public RelayCommand RepairRefreshCommand { get; }
    public AsyncRelayCommand RepairChooseImageCommand { get; }
    public RelayCommand RepairNextCommand { get; }
    public RelayCommand RepairBackCommand { get; }
    public AsyncRelayCommand RepairApplyCommand { get; }
    public RelayCommand RepairStartOverCommand { get; }
    public RelayCommand OpenGuideCommand { get; }
    public RelayCommand OpenRepairGuideCommand { get; }

    public IReadOnlyList<DeviceModel> Models { get; private set; } = [];

    public ObservableCollection<PanelChoice> Panels { get; } = [];

    public ObservableCollection<DiskChoice> Disks { get; } = [];

    public ObservableCollection<ApplyLine> ApplyLines { get; } = [];

    public bool IsModelStep => _step == FlashStep.Model;
    public bool IsPanelStep => _step == FlashStep.Panel;
    public bool IsMemoryStep => _step == FlashStep.Memory;
    public bool IsImageStep => _step == FlashStep.Image;
    public bool IsCardStep => _step == FlashStep.Card;
    public bool IsConfirmStep => _step == FlashStep.Confirm;
    public bool IsFlashStep => _step == FlashStep.Flash;
    public bool IsVerifyStep => _step == FlashStep.Verify;
    public bool IsApplyStep => _step == FlashStep.Apply;
    public bool IsDoneStep => _step == FlashStep.Done;

    public bool ShowNext =>
        _step is FlashStep.Model or FlashStep.Panel or FlashStep.Memory or FlashStep.Image or FlashStep.Card
        || (_step == FlashStep.Apply && _applySucceeded);

    public bool ShowBack =>
        _step is FlashStep.Panel or FlashStep.Memory or FlashStep.Image or FlashStep.Card or FlashStep.Confirm
        || (_step == FlashStep.Flash && _flashFailed)
        || (_step == FlashStep.Verify && _verifyDone && !_verifyOk)
        || (_step == FlashStep.Apply && !_applySucceeded && !_isWriting);

    public bool ShowErase => IsConfirmStep;
    public bool ShowRefresh => IsCardStep;
    public bool ShowChooseImage => IsImageStep;
    public bool ShowApplyButton => IsVerifyStep && _verifyDone && _verifyOk;
    public bool ShowStartOver => IsDoneStep;

    public string CatalogError
    {
        get => _catalogError;
        private set => SetField(ref _catalogError, value);
    }

    public bool HasCatalogError => CatalogError.Length > 0;

    public DeviceModel? SelectedModel
    {
        get => _selectedModel;
        set
        {
            if (ReferenceEquals(_selectedModel, value))
            {
                return;
            }

            _selectedModel = value;
            RebuildPanels(value);
            OnChanged();
            OnChanged(nameof(ModelWarning));
            OnChanged(nameof(ShowOnePanel));
            Touch();
        }
    }

    /// <summary>
    /// Original is selected as soon as the model is chosen. A list box drops
    /// that selection when its items are replaced, so the choices are radio
    /// buttons driven from here instead.
    /// </summary>
    private void RebuildPanels(DeviceModel? model)
    {
        Panels.Clear();
        _selectedPanel = null;
        if (model is not null)
        {
            var preferred = model.FindPanel("original") ?? model.Panels.FirstOrDefault();
            foreach (var item in model.Panels)
            {
                var choice = new PanelChoice(this, item);
                Panels.Add(choice);
                if (ReferenceEquals(item, preferred))
                {
                    choice.SetSelected(true);
                    _selectedPanel = item;
                }
            }
        }

        OnChanged(nameof(SelectedPanel));
        OnChanged(nameof(PanelWarning));
    }

    internal void SelectPanel(PanelChoice choice)
    {
        foreach (var item in Panels)
        {
            if (!ReferenceEquals(item, choice))
            {
                item.SetSelected(false);
            }
        }

        _selectedPanel = choice.Panel;
        OnChanged(nameof(SelectedPanel));
        OnChanged(nameof(PanelWarning));
        Touch();
    }

    public string ModelWarning => _selectedModel?.Warning ?? "";

    public bool ShowOnePanel => _selectedModel is not null && _selectedModel.Panels.Count == 1;

    public PanelVariant? SelectedPanel
    {
        get => _selectedPanel;
        private set
        {
            if (ReferenceEquals(_selectedPanel, value))
            {
                return;
            }

            _selectedPanel = value;
            OnChanged();
            OnChanged(nameof(PanelWarning));
            Touch();
        }
    }

    public string PanelWarning => _selectedPanel?.Warning ?? "";

    public bool IsDdr3
    {
        get => _memoryChosen && _memory == MemoryKind.Ddr3;
        set
        {
            if (!value)
            {
                return;
            }

            ChooseMemory(MemoryKind.Ddr3);
        }
    }

    public bool IsDdr4
    {
        get => _memoryChosen && _memory == MemoryKind.Ddr4;
        set
        {
            if (!value)
            {
                return;
            }

            ChooseMemory(MemoryKind.Ddr4);
        }
    }

    public string ImagePath
    {
        get => _imagePath;
        private set
        {
            if (SetField(ref _imagePath, value))
            {
                Touch();
                if (value.Length > 0)
                {
                    _ = RememberSeenAsync(value);
                }
            }
        }
    }

    public string ImageNotice
    {
        get => _imageNotice;
        private set => SetField(ref _imageNotice, value);
    }

    public bool ShowImageNotice
    {
        get => _showImageNotice;
        private set => SetField(ref _showImageNotice, value);
    }

    public DiskChoice? SelectedDisk
    {
        get => _selectedDisk;
        set
        {
            if (ReferenceEquals(_selectedDisk, value))
            {
                return;
            }

            _selectedDisk = value;
            _typedName = "";
            _largeConfirmed = false;
            OnChanged();
            OnChanged(nameof(TypedName));
            OnChanged(nameof(LargeConfirmed));
            OnChanged(nameof(ShowLargeCheck));
            OnChanged(nameof(EraseButton));
            OnChanged(nameof(ConfirmName));
            OnChanged(nameof(ConfirmSize));
            OnChanged(nameof(ConfirmPath));
            Touch();
        }
    }

    public string DiskMessage
    {
        get => _diskMessage;
        private set
        {
            if (SetField(ref _diskMessage, value))
            {
                OnChanged(nameof(HasDiskMessage));
            }
        }
    }

    public bool HasDiskMessage => DiskMessage.Length > 0;

    public string ConfirmName => _selectedDisk?.Disk.Name ?? "";

    public string ConfirmSize => _selectedDisk?.Disk.SizeText ?? "";

    public string ConfirmPath => _selectedDisk?.Disk.Id ?? "";

    public string TypedName
    {
        get => _typedName;
        set
        {
            if (SetField(ref _typedName, value))
            {
                Touch();
            }
        }
    }

    public bool ShowLargeCheck => _selectedDisk?.Disk.NeedsLargeDiskConfirmation == true;

    public bool LargeConfirmed
    {
        get => _largeConfirmed;
        set
        {
            if (SetField(ref _largeConfirmed, value))
            {
                Touch();
            }
        }
    }

    public string EraseButton =>
        _selectedDisk is null
            ? WizardText.EraseLabel("", "")
            : WizardText.EraseLabel(_selectedDisk.Disk.Name, _selectedDisk.Disk.SizeText);

    public string FlashStatus
    {
        get => _flashStatus;
        private set => SetField(ref _flashStatus, value);
    }

    public string BytesText => _meter.Amount;

    public string SpeedText
    {
        get => _speedText;
        private set => SetField(ref _speedText, value);
    }

    public double ProgressPercent
    {
        get => _progressPercent;
        private set => SetField(ref _progressPercent, value);
    }

    public bool ProgressIndeterminate
    {
        get => _progressIndeterminate;
        private set => SetField(ref _progressIndeterminate, value);
    }

    public string VerifyStatus
    {
        get => _verifyStatus;
        private set => SetField(ref _verifyStatus, value);
    }

    public string VerifySha
    {
        get => _verifySha;
        private set => SetField(ref _verifySha, value);
    }

    /// <summary>
    /// Shown while the image is being written and while the card is being
    /// checked against that image.
    /// </summary>
    public bool ShowDoNotRemove =>
        (_step == FlashStep.Flash && !_flashFailed) || (_step == FlashStep.Verify && !_verifyDone);

    public bool ShowChoiceSummary => _selectedModel is not null;

    public bool ShowSummaryModel => _selectedModel is not null;

    public string SummaryModel => _selectedModel?.DisplayName ?? "";

    public bool ShowSummaryPanel =>
        _selectedModel is { Panels.Count: > 1 } && _selectedPanel is not null;

    public string SummaryPanel => _selectedPanel?.DisplayName ?? "";

    public bool ShowSummaryMemory => _memoryChosen;

    public string SummaryMemory => _memoryChosen ? MemoryWord(_memory) : "";

    public bool ShowSummaryImage => _imagePath.Length > 0;

    public string SummaryImage => _imagePath.Length == 0 ? "" : Path.GetFileName(_imagePath);

    public bool ShowSummaryCard => _selectedDisk is not null;

    public string SummaryCard => _selectedDisk?.Disk.ChoiceSummary ?? "";

    public string ApplyError
    {
        get => _applyError;
        private set => SetField(ref _applyError, value);
    }

    public bool ShowApplyError
    {
        get => _showApplyError;
        private set => SetField(ref _showApplyError, value);
    }

    public bool IsWriting
    {
        get => _isWriting;
        private set
        {
            if (SetField(ref _isWriting, value))
            {
                OnChanged(nameof(RepairTabEnabled));
                Touch();
            }
        }
    }

    public void Dispose()
    {
        _closed = true;
        ReleaseSession();
    }

    /// <summary>Last-resort message when something escaped a step's own catch.</summary>
    public void ShowFailure(string message)
    {
        Notice = message;
    }

    public string Notice
    {
        get => _notice;
        private set
        {
            if (SetField(ref _notice, value))
            {
                OnChanged(nameof(HasNotice));
            }
        }
    }

    public bool HasNotice => _notice.Length > 0;

    private string _notice = "";

    private void LoadCatalog()
    {
        try
        {
            string path = Path.Combine(AppContext.BaseDirectory, "devices.json");
            var catalog = DeviceCatalog.LoadFile(path);
            _catalog = catalog;
            Models = catalog.Models;
            OnChanged(nameof(Models));
            CatalogError = "";
        }
        catch (Exception ex)
        {
            Models = [];
            OnChanged(nameof(Models));
            CatalogError = StepFailure.Format("Loading the device list", ex);
        }
    }

    private void ChooseMemory(MemoryKind memory)
    {
        _memoryChosen = true;
        _memory = memory;
        OnChanged(nameof(IsDdr3));
        OnChanged(nameof(IsDdr4));
        Touch();
    }

    private bool CanGoNext()
    {
        if (IsWriting)
        {
            return false;
        }

        return _step switch
        {
            FlashStep.Model => _selectedModel is not null,
            FlashStep.Panel => _selectedPanel is not null,
            FlashStep.Memory => _memoryChosen,
            FlashStep.Image => _imagePath.Length > 0,
            FlashStep.Card => _selectedDisk is not null,
            FlashStep.Apply => _applySucceeded,
            _ => false
        };
    }

    private bool CanGoBack()
    {
        if (IsWriting)
        {
            return false;
        }

        return ShowBack;
    }

    private bool CanErase()
    {
        if (IsWriting || !IsConfirmStep || !WritesAllowed || _selectedDisk is null || _selectedPanel is null || !_memoryChosen)
        {
            return false;
        }

        if (_imagePath.Length == 0)
        {
            return false;
        }

        if (!DiskSafety.PhraseMatches(_typedName))
        {
            return false;
        }

        if (_selectedDisk.Disk.NeedsLargeDiskConfirmation && !_largeConfirmed)
        {
            return false;
        }

        return true;
    }

    private bool CanApply()
    {
        return !IsWriting
            && IsVerifyStep
            && _verifyOk
            && WritesAllowed
            && _session is not null
            && _selectedPanel is not null
            && _memoryChosen;
    }

    private void GoNext()
    {
        if (!CanGoNext())
        {
            return;
        }

        switch (_step)
        {
            case FlashStep.Model:
                SetStep(ModelHasOnePanel ? FlashStep.Memory : FlashStep.Panel);
                break;
            case FlashStep.Panel:
                SetStep(FlashStep.Memory);
                break;
            case FlashStep.Memory:
                SetStep(FlashStep.Image);
                break;
            case FlashStep.Image:
                RefreshDisks();
                SetStep(FlashStep.Card);
                break;
            case FlashStep.Card:
                SetStep(FlashStep.Confirm);
                break;
            case FlashStep.Apply:
                ReleaseSession();
                SetStep(FlashStep.Done);
                break;
        }
    }

    private void GoBack()
    {
        if (!CanGoBack())
        {
            return;
        }

        if (_step is FlashStep.Flash or FlashStep.Verify or FlashStep.Apply)
        {
            _typedName = "";
            _largeConfirmed = false;
            OnChanged(nameof(TypedName));
            OnChanged(nameof(LargeConfirmed));
            ReleaseSession();
            _flashFailed = false;
            SetStep(FlashStep.Confirm);
            return;
        }

        var previous = _step switch
        {
            FlashStep.Panel => FlashStep.Model,
            FlashStep.Memory => ModelHasOnePanel ? FlashStep.Model : FlashStep.Panel,
            FlashStep.Image => FlashStep.Memory,
            FlashStep.Card => FlashStep.Image,
            FlashStep.Confirm => FlashStep.Card,
            FlashStep.Model => FlashStep.Model,
            FlashStep.Done => FlashStep.Done,
            FlashStep.Flash => FlashStep.Confirm,
            FlashStep.Verify => FlashStep.Confirm,
            FlashStep.Apply => FlashStep.Confirm,
            _ => throw new ArgumentOutOfRangeException(nameof(_step), _step, "Unhandled step."),
        };
        SetStep(previous);
    }

    private bool ModelHasOnePanel => _selectedModel is { Panels.Count: 1 };

    private void StartOver()
    {
        ReleaseSession();
        _imagePath = "";
        _memoryChosen = false;
        _selectedDisk = null;
        _typedName = "";
        _largeConfirmed = false;
        _flashFailed = false;
        _verifyDone = false;
        _verifyOk = false;
        _applySucceeded = false;
        _showApplyError = false;
        _showImageNotice = false;
        ApplyLines.Clear();
        Disks.Clear();
        SelectedModel = null;
        OnChanged(nameof(ImagePath));
        OnChanged(nameof(IsDdr3));
        OnChanged(nameof(IsDdr4));
        OnChanged(nameof(SelectedDisk));
        OnChanged(nameof(TypedName));
        OnChanged(nameof(LargeConfirmed));
        OnChanged(nameof(ShowLargeCheck));
        OnChanged(nameof(EraseButton));
        OnChanged(nameof(ConfirmName));
        OnChanged(nameof(ConfirmSize));
        OnChanged(nameof(ConfirmPath));
        OnChanged(nameof(ShowApplyError));
        OnChanged(nameof(ShowImageNotice));
        SetStep(FlashStep.Model);
    }

    private async Task ChooseImageAsync()
    {
        if (PickImage is null)
        {
            return;
        }

        string? path = await PickImage().ConfigureAwait(true);
        if (path is null)
        {
            return;
        }

        if (path.Length == 0)
        {
            ImagePath = "";
            ImageNotice = WizardText.ImageNotLocal;
            ShowImageNotice = true;
            return;
        }

        ImagePath = path;
    }

    private void RefreshDisks()
    {
        DiskChoice? previous = _selectedDisk;
        Disks.Clear();
        SelectedDisk = null;
        try
        {
            foreach (var disk in _backend.ListDisks())
            {
                Disks.Add(new DiskChoice(disk));
            }

            if (previous is not null)
            {
                foreach (var row in Disks)
                {
                    if (string.Equals(row.Disk.Id, previous.Disk.Id, StringComparison.Ordinal))
                    {
                        SelectedDisk = row;
                        break;
                    }
                }
            }

            DiskMessage = Disks.Count == 0 ? WizardText.NoDisks : "";
        }
        catch (Exception ex)
        {
            DiskMessage = StepFailure.Format("Listing disks", ex);
        }
    }

    private async Task EraseAsync()
    {
        if (!CanErase() || _selectedDisk is null)
        {
            return;
        }

        var disk = _selectedDisk.Disk;
        var authorization = new WriteAuthorization
        {
            DiskId = disk.Id,
            TypedName = _typedName,
            LargeDiskConfirmed = _largeConfirmed
        };

        _flashFailed = false;
        FlashStatus = WizardText.FlashWriting;
        _bytesWritten = 0;
        _meter.Reset();
        _writeClock.Restart();
        OnChanged(nameof(BytesText));
        SpeedText = "";
        ProgressPercent = 0;
        ProgressIndeterminate = false;
        SetStep(FlashStep.Flash);
        IsWriting = true;

        long wrote = 0;
        try
        {
            long? size;
            using (var probe = File.OpenRead(_imagePath))
            {
                size = GzipImageWriter.TryReadUncompressedSize(probe);
            }

            if (size is null or <= 0)
            {
                ProgressIndeterminate = true;
            }

            ReleaseSession();
            _session = _backend.OpenForWrite(disk, authorization);
            _authorization = authorization;
            _openedDisk = disk;
            OnChanged(nameof(RepairTabEnabled));

            string path = _imagePath;
            var stream = _session.Stream;
            var result = await Task.Run(() =>
            {
                using var gzip = File.OpenRead(path);
                return GzipImageWriter.Write(gzip, stream, new ByteProgress(count =>
                {
                    Interlocked.Exchange(ref wrote, count);
                    Dispatcher.UIThread.Post(() => ShowProgress(count, size));
                }));
            }).ConfigureAwait(true);

            _imageLength = result.Length;
            _imageHash = result.Sha256;
            IsWriting = false;
            await VerifyAsync().ConfigureAwait(true);
        }
        catch (Exception ex)
        {
            IsWriting = false;
            _flashFailed = true;
            long written = Interlocked.Read(ref wrote);
            string step = written > 0
                ? "Writing at " + (written / 1_000_000_000d).ToString("0.0", CultureInfo.InvariantCulture) + " GB"
                : "Opening the card";
            FlashStatus = StepFailure.Format(step, ex);
            if (written > 0)
            {
                FlashStatus += " " + WizardText.FlashFailed;
            }

            ReleaseSession();
            Touch();
        }
    }

    private void ShowProgress(long count, long? size)
    {
        _bytesWritten = count;
        _meter.Advance(count, size is > 0 ? size : null, _writeClock.Elapsed.TotalSeconds);
        OnChanged(nameof(BytesText));
        SpeedText = _meter.Rate;
        if (size is null or <= 0 || count > size.Value)
        {
            ProgressIndeterminate = true;
            return;
        }

        ProgressIndeterminate = false;
        ProgressPercent = count * 100.0 / size.Value;
    }

    private async Task VerifyAsync()
    {
        if (_session is null)
        {
            return;
        }

        _verifyDone = false;
        _verifyOk = false;
        VerifySha = "";
        VerifyStatus = WizardText.VerifyReading;
        SetStep(FlashStep.Verify);
        IsWriting = true;

        try
        {
            var stream = _session.Stream;
            long length = _imageLength;
            string expected = _imageHash;
            var result = await Task.Run(() => ImageVerifier.Verify(stream, length, expected)).ConfigureAwait(true);
            VerifySha = WizardText.Sha256Line(result.ActualSha256);
            _verifyOk = result.Matches;
            VerifyStatus = result.Matches ? WizardText.VerifyOk : WizardText.VerifyBad;
            if (!result.Matches)
            {
                ReleaseSession();
            }
        }
        catch (Exception ex)
        {
            _verifyOk = false;
            VerifyStatus = StepFailure.Format("Verifying", ex);
            ReleaseSession();
        }
        finally
        {
            _verifyDone = true;
            IsWriting = false;
            Touch();
        }
    }

    private async Task ApplyAsync()
    {
        if (!CanApply() || _session is null || _openedDisk is null || _authorization is null || _selectedPanel is null)
        {
            return;
        }

        ApplyLines.Clear();
        ApplyError = "";
        ShowApplyError = false;
        _applySucceeded = false;
        SetStep(FlashStep.Apply);
        IsWriting = true;

        var stream = _session.Stream;
        var memory = _memory;
        string dtb = _selectedPanel.Dtb;
        var disk = _openedDisk;
        var authorization = _authorization;

        try
        {
            // The same rules as the flash, checked again before this write.
            DiskSafety.EnsureCanWrite(disk, authorization);
            await Task.Run(() =>
            {
                using var card = CardSession.Open(stream);
                card.Apply(memory, dtb);
            }).ConfigureAwait(true);

            ApplyLines.Add(new ApplyLine(WizardText.ApplyBootloader));
            ApplyLines.Add(new ApplyLine(WizardText.ApplyBootLine));
            ApplyLines.Add(new ApplyLine(WizardText.ApplyDtb));
            ApplyLines.Add(new ApplyLine(WizardText.ApplyReady));
            _applySucceeded = true;
        }
        catch (CardException ex)
        {
            ApplyError = ex.Problem switch
            {
                CardProblem.DeviceTreeMissing => WizardText.MissingTree(dtb),
                CardProblem.NotARedivivaCard => WizardText.NotRediviva,
                _ => ex.Message
            };
            ApplyError = "Applying boot files. " + ApplyError;
            ShowApplyError = true;
            ReleaseSession();
        }
        catch (Exception ex)
        {
            ApplyError = StepFailure.Format("Applying boot files", ex);
            ShowApplyError = true;
            ReleaseSession();
        }
        finally
        {
            IsWriting = false;
            Touch();
        }
    }

    private void ReleaseSession()
    {
        var session = _session;
        _session = null;
        _authorization = null;
        _openedDisk = null;
        OnChanged(nameof(RepairTabEnabled));
        if (session is null)
        {
            return;
        }

        try
        {
            session.Dispose();
        }
        catch (IOException)
        {
            // Unlocking can fail after the write already reported its own error.
        }
    }

    private void SetStep(FlashStep step)
    {
        _step = step;
        OnChanged(nameof(IsModelStep));
        OnChanged(nameof(IsPanelStep));
        OnChanged(nameof(IsMemoryStep));
        OnChanged(nameof(IsImageStep));
        OnChanged(nameof(IsCardStep));
        OnChanged(nameof(IsConfirmStep));
        OnChanged(nameof(IsFlashStep));
        OnChanged(nameof(IsVerifyStep));
        OnChanged(nameof(IsApplyStep));
        OnChanged(nameof(IsDoneStep));
        Touch();
    }

    private void Touch()
    {
        OnChanged(nameof(ShowNext));
        OnChanged(nameof(ShowBack));
        OnChanged(nameof(ShowErase));
        OnChanged(nameof(ShowRefresh));
        OnChanged(nameof(ShowChooseImage));
        OnChanged(nameof(ShowApplyButton));
        OnChanged(nameof(ShowStartOver));
        OnChanged(nameof(ShowDoNotRemove));
        OnChanged(nameof(ShowChoiceSummary));
        OnChanged(nameof(ShowSummaryModel));
        OnChanged(nameof(SummaryModel));
        OnChanged(nameof(ShowSummaryPanel));
        OnChanged(nameof(SummaryPanel));
        OnChanged(nameof(ShowSummaryMemory));
        OnChanged(nameof(SummaryMemory));
        OnChanged(nameof(ShowSummaryImage));
        OnChanged(nameof(SummaryImage));
        OnChanged(nameof(ShowSummaryCard));
        OnChanged(nameof(SummaryCard));
        NextCommand.RaiseCanExecute();
        BackCommand.RaiseCanExecute();
        RefreshCommand.RaiseCanExecute();
        ChooseImageCommand.RaiseCanExecute();
        EraseCommand.RaiseCanExecute();
        ApplyCommand.RaiseCanExecute();
        StartOverCommand.RaiseCanExecute();
        RepairTouch();
    }

    private static string MemoryWord(MemoryKind memory)
    {
        return ImageBootloader.DisplayName(memory);
    }
}

public enum FlashStep
{
    Model,
    Panel,
    Memory,
    Image,
    Card,
    Confirm,
    Flash,
    Verify,
    Apply,
    Done
}

/// <summary>One panel radio button. Original starts selected.</summary>
public sealed class PanelChoice : Bindable
{
    private readonly MainViewModel _owner;
    private bool _isSelected;

    public PanelChoice(MainViewModel owner, PanelVariant panel)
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
                _owner.SelectPanel(this);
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

/// <summary>One row in the card list. The label matches the design's example shape.</summary>
public sealed class DiskChoice
{
    public DiskChoice(DiskInfo disk)
    {
        Disk = disk;
        Label = disk.Name + " — " + disk.SizeText + " — " + disk.Id;
        HasLargeNote = disk.NeedsLargeDiskConfirmation;
        LargeNote = HasLargeNote ? WizardText.LargeDiskNote : "";
    }

    public DiskInfo Disk { get; }

    public string Label { get; }

    public bool HasLargeNote { get; }

    public string LargeNote { get; }
}

/// <summary>One status line on the apply screen. The lines stay once they appear.</summary>
public sealed class ApplyLine
{
    public ApplyLine(string text)
    {
        Text = text;
    }

    public string Text { get; }
}

/// <summary>Reports a byte count without capturing a ref-like value.</summary>
file sealed class ByteProgress : IProgress<long>
{
    private readonly Action<long> _report;

    public ByteProgress(Action<long> report)
    {
        _report = report;
    }

    public void Report(long value) => _report(value);
}
