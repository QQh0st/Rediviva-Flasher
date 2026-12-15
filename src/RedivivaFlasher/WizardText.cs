// SPDX-License-Identifier: GPL-2.0-only
// Copyright (C) 2026 Dan Tappan

namespace RedivivaFlasher;

/// <summary>
/// The sentences the window shows. docs/DESIGN.md is the source.
/// Text the design marks as inferred is not marked again on screen.
/// </summary>
public static class WizardText
{
    public const string WindowTitle = "Rediviva Flasher";
#if LINUX_DISK
    public const string VersionLine = "Version 0.4. Linux. For 640×480 H700 handhelds.";
#elif WINDOWS_DISK
    public const string VersionLine = "Version 0.4. Windows. For 640×480 H700 handhelds.";
#else
    public const string VersionLine = "Version 0.4. For 640×480 H700 handhelds.";
#endif
#if LINUX_DISK
    public const string AdminBanner =
        "Writing the card needs pkexec from polkit. It was not found, so the write buttons stay off. The window itself does not run as root.";
#elif WINDOWS_DISK
    public const string AdminBanner =
        "This program needs administrator rights. Windows only allows a raw write to the card from an elevated program.";
#else
    public const string AdminBanner =
        "This build cannot write a card.";
#endif
    public const string FlashTab = "Flash a card";
    public const string RepairTab = "It didn't boot";

    /// <summary>The illustrated guide. The repair link is this URL plus its section anchor.</summary>
    public const string GuideUrl =
        "https://github.com/QQh0st/Rediviva-Flasher/blob/main/docs/flashing.md";

    public const string GuideRepairUrl = GuideUrl + "#it-didnt-boot";
    public const string GuideLink = "Step-by-step guide";

    public const string ModelHeading = "Which handheld do you have?";
    public const string ModelBody =
        "If you are unsure of your model, please look for it on the device or the box it came in.\n";
    public const string Next = "Next";
    public const string Back = "Back";

    public const string PanelHeading = "Which panel do you have?";
    public const string PanelBody =
        "A Rev6 or v2 panel is the same handheld with a later LCD. It is still 640×480. Rediviva Flasher cannot detect the panel.";
    public const string OnePanel = "This model has one panel. Continue.";

    public const string MemoryHeading = "Which memory does this handheld have?";
    public const string MemoryLead =
        "These handhelds shipped with DDR4, but a few have been reported with LPDDR3/DDR3. ";
    public const string MemoryEmphasis =
        "Pick DDR4 unless an earlier flash already showed yours is LPDDR3/DDR3.";
    public const string MemoryTail =
        " If the power LED doesn't come on, use the \"It didn't boot\" tab to switch to LPDDR3/DDR3. You won't need to flash the card again.";
    public const string MemoryDdr3 = "LPDDR3/DDR3";
    public const string MemoryDdr4 = "DDR4";
    public const string Ddr3 = "LPDDR3/DDR3";
    public const string Ddr4 = "DDR4";

    public const string ImageHeading = "Choose the Rediviva image";
    public const string ImageBody = "Pick the Rediviva .img.gz file.";
    public const string ImageDialogTitle = "Choose the Rediviva image";
    public const string ImageFilter = "Rediviva image (*.img.gz)";
    public const string ChooseImage = "Choose image…";
    public const string ImageNotLocal = "That file has no local path. Choose a file on this computer.";

    public const string CardHeading = "Choose the SD card";
    public const string CardBody =
        "Only removable disks are listed. The system disk is never listed. Unplug any card you want to keep.";
    public const string Refresh = "Refresh";
    public const string NoDisks = "No removable disk was found. Insert the card and choose Refresh.";
    public const string LargeDiskNote = "Larger than 512 GB. You will have to confirm this disk again.";

    public const string ConfirmHeading = "Confirm this card";
    public const string ConfirmBody = "Everything on this card will be erased.";
    public const string NameLabel = "Name:";
    public const string SizeLabel = "Size:";
    public const string PathLabel = "Path:";
    public const string TypeName = "\n\nType this line to confirm:";
    public const string ConfirmPhrase = "yeah man, I wanna do it";
    public const string LargeCheck = "This disk is larger than 512 GB. I still want to erase it.";

    public const string FlashHeading = "Flashing";
    public const string DoNotRemove = "DO NOT REMOVE THE CARD";
    public const string FlashWriting = "Writing the image. Do not remove the card.";
    public const string FlashFailed = "The write failed. The card is incomplete. Flash it again before you use it.";

    public const string VerifyHeading = "Checking the card";
    public const string VerifyReading = "Reading the card back and comparing it to the image.";
    public const string VerifyOk = "The card matches the image.";
    public const string VerifyBad = "The card does not match the image. Do not boot it. Flash it again.";
    public const string ApplyButton = "Apply model and panel";

    public const string ApplyHeading = "Setting the model, panel, and memory";
    public const string ApplyBody =
        "This writes the bootloader at 8 KiB, sets the LPDDR3/DDR3 overlay line to match the memory type, and copies the chosen device tree to dtb.img. A fresh card does not boot until dtb.img exists.";
    public const string ApplyBootloader = "Writing the bootloader…";
    public const string ApplyBootLine = "Updating the boot line…";
    public const string ApplyDtb = "Copying dtb.img…";
    public const string ApplyReady = "The card is ready to boot.";

    public const string DoneHeading = "The card is ready";
    public const string DoneInsert =
        "Put the card in the handheld and turn it on by holding the power button until you see the power LED illuminate.";
    public const string DoneResize =
        "The first boot has additional first-time setup that will take around 1 minute and will restart once before getting to the UI. All future boots should be around 15 seconds on high quality micro sd cards.";
    public const string DoneSee = "What you should see";
    public const string DoneCharcoal = "A charcoal screen, with no background picture.";
    public const string DoneColors = "Ivory text, an orchid pink selection, and champagne gold labels.";
    public const string DoneLauncher = "A blooming pink flower";
    public const string DoneRepair =
        "\nIf you never get a picture, open \"It didn't boot\". Do not flash the card again until you have tried that tab.";
    public const string StartOver = "Start over";

    public const string SummaryModel = "Model";
    public const string SummaryPanel = "Panel";
    public const string SummaryMemory = "Memory";
    public const string SummaryImage = "Image";
    public const string SummaryCard = "Card";

    public static string Sha256Line(string hex) => "SHA-256: " + hex;

    public static string MissingTree(string name) =>
        "The image has no device tree named " + name + ". The card was not changed by this step. Flash a current Rediviva image.";

    public const string NotRediviva =
        "This card has no REDIVIVA boot partition. The image is not a Rediviva card. Apply did not change it.";

    public static string EraseLabel(string name, string size) => "Erase " + name + " (" + size + ")";

    public const string RepairCardNote =
        "This changes a card you already flashed. It does not write the image again.";
    public const string RepairReading = "Reading the card…";
    public const string RepairSymptomHeading = "What happened?";
    public const string SymptomNoPower = "No power light (the power LED never comes on)";
    public const string SymptomScreen = "The light comes on but the screen stays black or is garbled";
    public const string SymptomButtons = "The buttons do the wrong things";
    public const string SymptomMove = "I want to move this card to a different handheld";
    public const string RepairSummaryFix = "Fix";
    public const string RepairSummaryHandheld = "Handheld";
    public const string RepairSummaryNoPower = "No power light";
    public const string RepairSummaryScreen = "Black or garbled screen";
    public const string RepairSummaryButtons = "Wrong buttons";
    public const string RepairSummaryMove = "Another handheld";

    public const string RepairScreenBody = "This writes dtb.img. The bootloader is not changed.";
    public const string RepairPairNote =
        "Some handhelds look alike and share a board. Picking the wrong one of a pair is the usual cause.";
    public const string RepairMoveHeading = "Which handheld should this card boot?";
    public const string RepairMoveBody = "This sets the screen and the memory for the handheld you pick.";

    public const string RepairSwitchHeading = "Switch the memory";
    public const string RepairOfferUnknown =
        "The memory on this card could not be read. Pick LPDDR3/DDR3 or DDR4. The bootloader and the overlay line change. dtb.img stays as it is.";
    public const string RepairMemoryChoice = "Which memory should this card use?";
    public const string RepairMostAreDdr4 = "Most handhelds are DDR4.";
    public const string RepairNotSure = "Not sure";
    public const string RepairNotSureNote =
        "Not sure uses DDR4. If the power light doesn't come on, come back and pick \"No power light\". That is a single screen.";
    public const string RepairNoBootloaderFolder =
        "This card has no bootloader folder. Choose a bootloader file.";
    public const string RepairChooseImage = "Choose file…";
    public const string BootloaderFilter = "Bootloader (*.bin)";
    public const string RepairDialogTitle = "Choose a bootloader file";
    public const string RepairLargeCheck = "This disk is larger than 512 GB. I still want to change it.";
    public const string RepairNotRediviva =
        "This card has no REDIVIVA boot partition. Nothing was changed.";

    public const string RepairColumnNow = "On the card now";
    public const string RepairColumnAfter = "After";
    public const string RepairRowHandheld = "Handheld";
    public const string RepairRowPanel = "Panel";
    public const string RepairRowMemory = "Memory";
    public const string RepairNotChanged = "not changed";
    public const string RepairUnknown = "not matched";
    public const string RepairMissing = "missing";
    public const string RepairConfirmHeading = "Confirm the change";
    public const string RepairNothing = "Nothing on this card would change.";
    public const string RepairApply = "Apply";
    public const string RepairDoneHeading = "The card was updated";
    public const string RepairDoneNext = "Put the card back in the handheld and turn it on.";

    public static string RepairOfferKnown(string from, string to) =>
        "This card is set for " + from + ". This switches it to " + to + ". The bootloader and the overlay line change. dtb.img stays as it is.";

    public static string RepairMemoryResult(string memory) =>
        "The memory type was switched to " + memory + ".";

    public static string RepairScreenResult(string screen) =>
        "dtb.img was replaced with the " + screen + " device tree.";

    public static string RepairBothResult(string memory, string screen) =>
        "The memory was set to " + memory + " and dtb.img was replaced with the " + screen + " device tree.";
}
