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
    public const string VersionLine = "Version 0.4. Windows. For 640×480 H700 handhelds.";
    public const string AdminBanner =
        "This program needs administrator rights. Windows only allows a raw write to the card from an elevated program.";
    public const string FlashTab = "Flash a card";
    public const string RepairTab = "It didn't boot";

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
    public const string MemoryBody =
        "These models shipped with either LPDDR3/DDR3 or DDR4. You need the image that matches the memory. The bootloader and the DDR3 overlay line must match each other. If they do not, the handheld does not boot.\n";
    public const string HowToTell = "How to tell";
    public const string MemoryDdr3 = "LPDDR3/DDR3";
    public const string MemoryDdr4 = "DDR4";
    public const string HowToTellVoltage =
        "After a successful boot the device reports DRAM voltage. 1.2 V means DDR3. 1.1 V means DDR4.";
    public const string HowToTellFirstBoot =
        "If the handheld has never booted Rediviva, it has no on-screen way to show the memory type. Pick one image. If the repair tab's first symptom matches what you see, switch DDR there instead of flashing the whole card again.";
    public const string Ddr3 = "DDR3";
    public const string Ddr4 = "DDR4";

    public const string ImageHeading = "Choose the Rediviva image";
    public const string ImageBody =
        "Pick the .img.gz file for the memory type you selected. That choice decides the bootloader this write uses.";
    public const string ImageDialogTitle = "Choose the Rediviva image";
    public const string ImageFilter = "Rediviva image (*.img.gz)";
    public const string ChooseImage = "Choose image…";
    public const string Ddr3Hint = "This write uses the LPDDR3/DDR3 bootloader.";
    public const string Ddr4Hint = "This write uses the DDR4 bootloader.";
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
    public const string FlashWriting = "Writing the image. Do not remove the card.";
    public const string FlashFailed = "The write failed. The card is incomplete. Flash it again before you use it.";

    public const string VerifyHeading = "Checking the card";
    public const string VerifyReading = "Reading the card back and comparing it to the image.";
    public const string VerifyOk = "The card matches the image.";
    public const string VerifyBad = "The card does not match the image. Do not boot it. Flash it again.";
    public const string VerifyNote =
        "This check is the image itself. The next step writes dtb.img and may change the boot line. The card will then differ from the file. That is expected.";
    public const string ApplyButton = "Apply model and panel";

    public const string ApplyHeading = "Setting the model, panel, and memory";
    public const string ApplyBody =
        "This writes the bootloader at 8 KiB, sets the DDR3 overlay line to match the memory type, and copies the chosen device tree to dtb.img. A fresh card does not boot until dtb.img exists.";
    public const string ApplyBootloader = "Writing the bootloader…";
    public const string ApplyBootLine = "Updating the boot line…";
    public const string ApplyDtb = "Copying dtb.img…";
    public const string ApplyReady = "The card is ready to boot.";

    public const string DoneHeading = "The card is ready";
    public const string DoneInsert =
        "Put the card in the handheld and turn it on by holding the power button until you see the power LED illuminate.";
    public const string DoneResize =
        "The storage partition is marked to be resized on first boot. Leave the handheld on until the launcher is on screen.\n";
    public const string DoneSee = "What you should see";
    public const string DoneCharcoal = "A charcoal screen, with no background picture.";
    public const string DoneColors = "Ivory text, an orchid pink selection, and champagne gold labels.";
    public const string DoneLauncher = "A blooming pink flower";
    public const string DoneRepair =
        "\nIf you never get a picture, open It didn't boot. Do not flash the card again until you have tried that tab.";
    public const string StartOver = "Start over";

    public const string RepairHeading = "It didn't boot";
    public const string RepairIntro =
        "This changes a card you already flashed. It does not write the image again. Pick what you saw, then pick the card. To move the card to another handheld, set the memory and the screen.";

    public const string SwitchHeading = "Move this card to another handheld";
    public const string SwitchBody = "Pick the memory, the screen, or both.";
    public const string SwitchDevice = "Which handheld should this card boot?";
    public const string SwitchPanel = "Which panel?";
    public const string SwitchBothDone = "The memory and the screen were set. Put the card back in the handheld.";
    public const string SwitchScreenDone = "dtb.img was replaced. Put the card back in the handheld.";

    public static string Sha256Line(string hex) => "SHA-256: " + hex;

    public static string MissingTree(string name) =>
        "The image has no device tree named " + name + ". The card was not changed by this step. Flash a current Rediviva image.";

    public const string NotRediviva =
        "This card has no REDIVIVA boot partition. The image is not a Rediviva card. Apply did not change it.";

    public static string EraseLabel(string name, string size) => "Erase " + name + " (" + size + ")";

    public const string RepairReadout = "What this card has now";
    public const string SymptomNoPower = "No power light, or nothing at all";
    public const string SymptomNoPowerBody =
        "Pick LPDDR3/DDR3 or DDR4. The bootloader stored on the card is written at 8 KiB and the overlay line is set to match. dtb.img stays as it is.";
    public const string RepairMemoryChoice = "Which memory should this card use?";
    public const string RepairNoBootloaderFolder =
        "This card has no bootloader folder. Choose an image file.";
    public const string RepairChooseImage = "Choose image…";
    public const string BootloaderFilter = "Bootloader (*.bin)";
    public const string RepairDialogTitle = "Choose the other image";
    public const string RepairAskKind =
        "Which memory does this bootloader match?";
    public const string SymptomScreen = "The light is on, but the screen is black or garbled";
    public const string SymptomScreenBody =
        "This copies the other panel's device tree to dtb.img. The bootloader is not changed.";
    public const string OnePanelRepair =
        "This model has one panel. Switching panels will not fix it. Check the model, or flash the card again.";
    public const string SymptomButtons = "The buttons are wrong";
    public const string SymptomButtonsBody =
        "These pairs use different device trees: RG40XX H and RG40XX V, RG35XX Plus and RG28XX, RG35XX H and RG35XX Pro. This copies the other model's device tree to dtb.img. The bootloader is not changed.";
    public const string Unpaired =
        "This model has no paired device tree. Pick the model printed on the case.";
    public const string RepairLargeCheck = "This disk is larger than 512 GB. I still want to change it.";
    public const string RepairNotRediviva =
        "This card has no REDIVIVA boot partition. Nothing was changed.";
    public const string RepairMemoryDone = "The memory type was switched. Put the card back in the handheld.";
    public const string RepairPanelDone =
        "dtb.img was replaced. Put the card back in the handheld. If the picture is still wrong, try the third symptom.";
    public const string RepairModelDone = "dtb.img was replaced. Put the card back in the handheld.";

    public static string SwitchMemory(string name, string size) => "Switch the memory on " + name + " (" + size + ")";

    public static string SetCard(string name, string size) =>
        "Set the memory and the screen on " + name + " (" + size + ")";

    public static string SetMemoryAndScreen(string memory, string screen, string name, string size) =>
        "Set " + memory + " and the " + screen + " screen on " + name + " (" + size + ")";

    public static string CopyScreen(string screen, string name, string size) =>
        "Copy the " + screen + " device tree onto " + name + " (" + size + ")";

    public static string CopyPanel(string panel, string name, string size) =>
        "Copy the " + panel + " device tree onto " + name + " (" + size + ")";

    public static string CopyModel(string model, string name, string size) =>
        "Copy the " + model + " device tree onto " + name + " (" + size + ")";
}
