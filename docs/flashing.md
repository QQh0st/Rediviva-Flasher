# Flashing Rediviva

This guide writes Rediviva to a micro SD card for a 640x480 Allwinner H700 handheld.

Writing the image erases the whole card. Copy off saves, save states, and ROMs first.

## Contents

- [Supported handhelds](#supported-handhelds)
- [What to download](#what-to-download)
- [Check the downloads](#check-the-downloads)
- [Install the flasher](#install-the-flasher)
- [Flash the card](#flash-the-card)
- [It didn't boot](#it-didnt-boot)
- [First boot](#first-boot)
- [Adding games](#adding-games)
- [SSH and Samba](#ssh-and-samba)
- [Coming from another OS](#coming-from-another-os)
- [Technical notes](#technical-notes)
- [Advanced manual steps](manual-flashing.md)

## Supported handhelds

Rediviva Flasher lists these models:

- RG35XX Pro
- RG40XX V
- RG40XX H
- RG35XX SP
- RG28XX
- RG35XX (2024)
- RG35XX H
- RG35XX Plus

RG35XX Pro and RG28XX have one panel. RG40XX V, RG40XX H, and RG35XX SP have an original panel and a v2 panel. RG35XX (2024), RG35XX H, and RG35XX Plus have an original panel and a Rev6 panel. A later panel is still 640x480.

Some pairs share a board, and the program cannot tell them apart: RG35XX Pro and RG35XX H, RG40XX V and RG40XX H, RG28XX and RG35XX Plus. Use the name on the case or the box.

The RG34XX, RG34XX-SP, RG-SP, and RG CubeXX are not supported. Their screens are not 640x480. See [Device support](https://github.com/QQh0st/Rediviva/blob/main/documentation/DEVICE-SUPPORT.md) in the Rediviva firmware repo.

### Memory

These handhelds shipped with DDR4, and a few have been reported with LPDDR3/DDR3. Rediviva publishes one image, built for DDR4. Pick DDR4 unless an earlier flash already showed yours is LPDDR3/DDR3. Choosing LPDDR3/DDR3 writes the matching bootloader onto that same image. If the power light does not come on, [It didn't boot](#it-didnt-boot) can switch the memory without flashing the card again.

## What to download

1. Rediviva Flasher, from <https://github.com/QQh0st/Rediviva-Flasher/releases>. On Windows, download the zip and the `.sha256` file next to it. On Linux, download the AppImage and its `.sha256` file. The [README](../README.md) has the Linux install steps. The program's title line says Version 0.5.
2. The Rediviva image, from <https://github.com/QQh0st/Rediviva/releases>. The file is named `Rediviva-H700.aarch64-YYYYMMDD-DDR4.img.gz`, with the build date in place of `YYYYMMDD`, plus its `.sha256` file.

There is one image for every handheld. The `-DDR4` name does not mean you need a second file for LPDDR3/DDR3. Do not unpack the `.img.gz`. The flasher reads it as it is.

A card written by a plain image writer, such as balenaEtcher or Raspberry Pi Imager, does not get the model, panel, and memory files the handheld needs, so it does not boot. Rediviva Flasher is highly recommended, but for the skilled, it can be done manually by following [these steps](manual-flashing.md) in PowerShell/Terminal.

## Check the downloads

Each `.sha256` file is one line: the hash, two spaces, then the file name. Keep each file next to its `.sha256` file. In PowerShell, from the download folder:

```powershell
foreach ($sum in Get-ChildItem *.sha256) {
    $expected = (Get-Content $sum.FullName).Split(' ')[0]
    $file     = $sum.FullName -replace '\.sha256$', ''
    $actual   = (Get-FileHash $file -Algorithm SHA256).Hash
    "{0}  {1}" -f ($actual -eq $expected), (Split-Path $file -Leaf)
}
```

Each line should start with `True`. PowerShell's `-eq` ignores case, so the uppercase hash from `Get-FileHash` matches the lowercase hash in the file. If a line says `False`, download that file again.

On Linux: `sha256sum -c *.sha256`. Each line should end in `OK`.

## Install the flasher

1. Extract the Windows zip to a folder.
2. Leave `devices.json` in the same folder as `RedivivaFlasher.exe`. The program reads the handheld list from that folder.
3. Start `RedivivaFlasher.exe`. Windows asks for administrator permission, because writing a card needs it. If you decline, a banner stays on screen and the buttons that write to the card stay off.

Windows SmartScreen may show "Windows protected your PC" the first time, because the flasher is not code-signed yet. Choose **More info**, then **Run anyway**.

## Flash the card

The pictures follow one handheld with a single panel. Stay on **Flash a card**.

1. Pick the handheld. Use the name on the device or the box, then click **Next**.

    ![Choose the handheld](images/flash-a-card/01-choose-handheld.png)

If the handheld has more than one panel, the next screen asks which one. A Rev6 or v2 panel is a later screen on the same model, and it is still 640x480. RG35XX Pro and RG28XX have one panel, so that screen is skipped and these pictures go on to memory.

2. Pick **DDR4** unless an earlier flash already showed yours is LPDDR3/DDR3, then click **Next**.

    ![Choose the memory](images/flash-a-card/02-choose-memory.png)

3. Click **Choose image** and pick the Rediviva `.img.gz` file. Leave the file packed, then click **Next**.

    ![Choose the image](images/flash-a-card/03-choose-image.png)

4. Choose the card. Only removable disks are listed, and the computer's own disk never is. Unplug any other card you want to keep, then click **Next**.

    ![Choose the card](images/flash-a-card/04-choose-card.png)

5. Check the name, size, and path. Everything on this card will be erased: type `yeah man, I wanna do it` and click the button that starts with Erase (it names the card and its size; pressing Enter does not start it, and a card larger than 512 GB also asks you to tick a box).

    ![Confirm the card](images/flash-a-card/05-confirm-card.png)

6. Wait while the image is written. Do not remove the card.

    ![Flashing](images/flash-a-card/06-flashing.png)

7. Wait while the program reads the card back and compares it to the image. Do not remove the card.

    ![Checking the card](images/flash-a-card/07-checking-the-card.png)

8. When the screen says the card matches the image, click **Apply model and panel**. That click sets the model, the panel, and the memory, and it does not run on its own.

    ![The card matches the image](images/flash-a-card/08-card-matches-image.png)

9. Wait until the screen says the card is ready to boot, then click **Next**.

    ![Setting the model, panel, and memory](images/flash-a-card/09-setting-model-panel-memory.png)

10. The card is ready. Put it in the handheld and hold the power button until the power light comes on.

    ![The card is ready](images/flash-a-card/10-the-card-is-ready.png)

If you never get a picture, use [It didn't boot](#it-didnt-boot). Do not flash the card again until you have tried that.

<a id="it-didnt-boot"></a>

## It didn't boot

Use this when the handheld does not start, or when you want to move a card you already flashed onto a different handheld. It changes the boot files on that card. It does not write the image again, and it does not erase the card.

Each path ends on the same kind of table. The left column, **On the card now**, is what the card has. The right column, **After**, is what will be written. Grey rows marked **not changed** are left alone. Red rows are the ones that will change. Click **Apply** only when those red rows are what you want. A card larger than 512 GB also asks you to tick a box.

<details>
<summary>The power light doesn't come on</summary>

1. Open **It didn't boot**, choose the card you already flashed, and click **Next**. The screen reads what is on the card now.

    ![Choose the card](images/repair-no-power/01-choose-card.png)

2. Choose **No power light (the power LED never comes on)**, then click **Next**. This path does not ask which handheld or panel.

    ![What happened](images/repair-no-power/02-what-happened.png)

3. The screen switches the card to the other memory: DDR4 becomes LPDDR3/DDR3, and the other way around. If the memory could not be read, pick LPDDR3/DDR3 or DDR4 yourself, then click **Next**.

    ![Switch the memory](images/repair-no-power/03-switch-memory.png)

4. Memory is the row that changes, and handheld and panel say **not changed**. Click **Apply**.

    ![Confirm the change](images/repair-no-power/04-confirm-the-change.png)

5. The screen says the memory type was switched. Put the card back in the handheld and turn it on.

    ![The card was updated](images/repair-no-power/05-the-card-was-updated.png)

</details>

<details>
<summary>The light comes on but the screen is black or garbled</summary>

1. Open **It didn't boot**, choose the card you already flashed, and click **Next**.
2. Choose **The light comes on but the screen stays black or is garbled**, then click **Next**.
3. Pick the handheld. If it has more than one panel, the next screen asks which one. RG35XX Pro and RG28XX have one panel, so that screen is skipped. These pairs share a board, and the program cannot tell them apart: RG35XX Pro and RG35XX H, RG40XX V and RG40XX H, RG28XX and RG35XX Plus. Use the name on the case.
4. Read the table and click **Apply**. Only `dtb.img` changes. The memory row says **not changed**.
5. Put the card back in the handheld and turn it on.

</details>

<details>
<summary>The buttons do the wrong things</summary>

1. Open **It didn't boot**, choose the card you already flashed, and click **Next**.
2. Choose **The buttons do the wrong things**, then click **Next**.
3. Pick the handheld. The screen says some handhelds look alike and share a board, and picking the wrong one of a pair is the usual cause. The pairs are RG35XX Pro and RG35XX H, RG40XX V and RG40XX H, and RG28XX and RG35XX Plus.
4. If that handheld has more than one panel, pick the panel. RG35XX Pro and RG28XX skip that screen. Only `dtb.img` changes. The bootloader is left as it is.
5. Read the table and click **Apply**, then put the card back in the handheld and turn it on.

</details>

<details>
<summary>I'm moving this card to a different handheld</summary>

1. Open **It didn't boot**, choose the card you already flashed, and click **Next**.

    ![Choose the card](images/repair-move-handheld/01-choose-card.png)

2. Choose **I want to move this card to a different handheld**, then click **Next**.

    ![What happened](images/repair-move-handheld/02-what-happened.png)

3. Pick the handheld this card should boot, then click **Next**.

    ![Choose the handheld](images/repair-move-handheld/03-choose-handheld.png)

4. If that handheld has more than one panel, pick the panel and click **Next**. A Rev6 or v2 panel is a later screen on the same model, and RG35XX Pro and RG28XX skip this screen because they have one panel.

    ![Choose the panel](images/repair-move-handheld/04-choose-panel.png)

5. Choose **DDR4**, **LPDDR3/DDR3**, or **Not sure**, then click **Next**. DDR4 is already selected, **Not sure** also uses DDR4 (the picture shows that choice), and LPDDR3/DDR3 is only when you know the handheld has it.

    ![Choose the memory](images/repair-move-handheld/05-choose-memory.png)

6. Read the table, then click **Apply**. In this picture the handheld and the panel change, and memory says **not changed** because Not sure keeps DDR4.

    ![Confirm the change](images/repair-move-handheld/06-confirm-the-change.png)

7. Put the card back in the handheld and turn it on.

    ![The card was updated](images/repair-move-handheld/07-the-card-was-updated.png)

</details>

## First boot

1. Put the card in the handheld. Hold the power button until the power light comes on.
2. The first boot takes about a minute and restarts once before you reach the screen you use. Later boots take about 15 seconds on a good micro SD card. Leave it on.
3. You should see a charcoal screen with no background picture, ivory text, an orchid pink selection, champagne gold labels, and a blooming pink flower.

On a PC, the card's boot partition shows up as `REDIVIVA`. That partition holds boot files only.

## Adding games

Games go under `/storage/roms`, one folder per system (for example `roms/gb`, `roms/gba`, `roms/snes`). Do not put games on the `REDIVIVA` partition a PC shows. Ways to copy them:

- A second card in the TF2 slot, formatted exFAT. Boot once with it inserted and Rediviva creates the `roms` folders on it.
- Over the network: the Samba share `games-roms` (below).
- From Linux: the ext4 `STORAGE` partition of the OS card, under `games-internal/roms`.

BIOS files, box art, and backing up saves are in the [RG35XX Pro guide](https://github.com/QQh0st/Rediviva/blob/main/projects/Rediviva/packages/ui/onion-launcher/docs/rg35xx-pro-guide.md). That guide is written for the RG35XX Pro.

## SSH and Samba

Both are off on a fresh card. Connect the handheld to Wi-Fi first.

1. On the handheld, open Settings, then Services.
2. Turn on SSH, Samba, or both.

### SSH

- User: `root`
- Password on a fresh card: `Rediviva` (capital R)

```bash
ssh root@<handheld-ip>
```

If you change the password, Samba uses the new one too.

### Samba

From Windows File Explorer, open `\\<handheld-ip>\`. The server name shown is `Rediviva`.

| Share | Folder on the handheld |
| --- | --- |
| `games-roms` | `/storage/roms` |
| `games-internal` | `/storage/games-internal` |
| `games-external` | `/storage/games-external` |
| `themes` | `/storage/roms/themes` |
| `config` | `/storage/.config` |
| `logs` | `/var/log` |
| `update` | `/storage/.update` |

Log in as `root` with the root password. Guest access is not supported.

## Coming from another OS

Back up everything on the card first: saves, save states, ROMs, BIOS files, and anything else you want to keep. Then flash the card with the steps above and copy your files back. Rediviva does not upgrade or convert another firmware's card in place.

## Technical notes

The window text is Version 0.5. The confirm line is `yeah man, I wanna do it`, and the erase button is labeled with the disk name and size. None of the buttons is the default button, so Enter does not start a write. A repair does not ask for the confirm line. It uses the table and **Apply**.

**Apply model and panel** runs only after the read-back matches. It writes the bootloader, sets the LPDDR3/DDR3 overlay line to match the memory you picked, and copies the chosen device tree to `dtb.img`. A fresh card does not boot until `dtb.img` exists. The no-power repair changes the bootloader and the overlay line and leaves `dtb.img` alone. The black-screen and wrong-buttons repairs replace `dtb.img` only. Moving a card can change both, and **Not sure** on that path is DDR4. If the card has no bootloader folder, a memory change asks you to choose a bootloader file.

The same layout, typed out for a terminal or for PowerShell, is in [Manual flashing](manual-flashing.md).

`devices.json` at the root of this repo is the handheld list. The build copies it next to `RedivivaFlasher.exe`, and the Linux AppImage carries the same file next to the program. The program reads that copy from the folder it starts in.

The image name comes from the Rediviva firmware build. The date is `OS_VERSION` in [`distributions/Rediviva/version`](https://github.com/QQh0st/Rediviva/blob/main/distributions/Rediviva/version). [`scripts/mkimage`](https://github.com/QQh0st/Rediviva/blob/main/scripts/mkimage) appends `-DDR4` and compresses the file to `.img.gz`. There is no second image. The device trees are listed in [`projects/Rediviva/config.xml`](https://github.com/QQh0st/Rediviva/blob/main/projects/Rediviva/config.xml), and [`scripts/check-h700-support`](https://github.com/QQh0st/Rediviva/blob/main/scripts/check-h700-support) fails the build if that list changes. How the image is built is in [`scripts/image`](https://github.com/QQh0st/Rediviva/blob/main/scripts/image).

On a fresh card, `ssh.enabled` and `samba.enabled` are `0`, `root.password` is `Rediviva`, and `boot` is `onion-launcher`, from [`system.cfg`](https://github.com/QQh0st/Rediviva/blob/main/projects/Rediviva/packages/rediviva/config/system/configs/system.cfg). The same password is `ROOT_PASSWORD` in [`distributions/Rediviva/options`](https://github.com/QQh0st/Rediviva/blob/main/distributions/Rediviva/options), which also sets the boot label `REDIVIVA`. The Samba shares are in [`smb.conf`](https://github.com/QQh0st/Rediviva/blob/main/projects/Rediviva/packages/network/samba/config/smb.conf).
