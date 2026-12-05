# Flashing Rediviva

This guide writes Rediviva to a micro SD card for a 640x480 Allwinner H700 handheld.

Writing the image erases the whole card. Copy off saves, save states, and ROMs first.

## Supported devices

Rediviva can be used on these Anbernic devices, including their later panel revisions:

* RG35XX SP
* RG35XX Plus
* RG35XX H
* RG40XX V
* RG35XX Pro
* RG40XXH
* RG28XX
* RG35XX

Sources: [README.md](../README.md), [projects/Rediviva/config.xml](../projects/Rediviva/config.xml) (the device trees), and [documentation/DEVICE-SUPPORT.md](../documentation/DEVICE-SUPPORT.md). [scripts/check-h700-support](../scripts/check-h700-support) fails the build if the device-tree list changes.

In Rediviva Flasher, RG35XX is listed as RG35XX (2024), and RG40XXH as RG40XX H (`devices.json` in the [Rediviva Flasher](https://github.com/QQh0st/Rediviva-Flasher) repo).

Some pairs share a board, and software cannot tell them apart: RG35XX Pro and RG35XX H, RG40XX V and RG40XXH, RG28XX and RG35XX Plus. Pick the model by the name printed on the case or the box.

The RG34XX, RG34XX-SP, RG-SP, and RG CubeXX are not supported. Their screens are not 640x480 ([documentation/DEVICE-SUPPORT.md](../documentation/DEVICE-SUPPORT.md), "Removed H700 boards").

### Memory type

These handhelds shipped with DDR4, but a few have been reported with DDR3. Rediviva publishes one image for both. The card needs the bootloader that matches the memory, and Rediviva Flasher writes it ([documentation/DEVICE-SUPPORT.md](../documentation/DEVICE-SUPPORT.md)).

Pick DDR4 unless an earlier flash already showed yours is LPDDR3/DDR3. If the power LED doesn't come on, use the flasher's **"It didn't boot"** tab to switch to LPDDR3/DDR3. You won't need to flash the card again ([Rediviva Flasher README](https://github.com/QQh0st/Rediviva-Flasher)).

## Supported flashing tool

Only Rediviva Flasher is supported for now. It runs on Windows x64.

Rediviva publishes one image for every model. After writing it, the flasher copies the device tree for your model and panel onto the card as `dtb.img`, and on LPDDR3/DDR3 handhelds writes the DDR3 bootloader and adds its overlay line. A card written by a plain image writer such as balenaEtcher or Raspberry Pi Imager has none of that, so it does not boot. Support for those tools may come later.

## What to download

1. Rediviva Flasher, from https://github.com/QQh0st/Rediviva-Flasher/releases : `RedivivaFlasher-0.4.0-win-x64.zip` and its `.sha256` file.
2. The Rediviva image, from https://github.com/QQh0st/Rediviva/releases : `Rediviva-H700.aarch64-YYYYMMDD-DDR4.img.gz` and its `.sha256` file.

`-DDR4` in the image name is the build's only image name. `YYYYMMDD` is the date from `OS_VERSION` in [distributions/Rediviva/version](../distributions/Rediviva/version). On the aarch64 image build, [scripts/image](../scripts/image) sets `DISTRO_ARCH` to `H700.aarch64` (`DEVICE` plus `TARGET_ARCH`) and, for `DISTRO_VERSION="devel"`, names the image `Rediviva-${DISTRO_ARCH}-${OS_VERSION}`. The arm pass does not write this disk image. [scripts/mkimage](../scripts/mkimage) appends `-DDR4` and compresses that file to `.img.gz`. LPDDR3/DDR3 handhelds use the same file ([documentation/DEVICE-SUPPORT.md](../documentation/DEVICE-SUPPORT.md)). Do not unpack the `.img.gz`. The flasher reads it as it is.

## Verify the downloads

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

1. Extract `RedivivaFlasher-0.4.0-win-x64.zip` to a folder.
2. Keep `devices.json` in the same folder as `RedivivaFlasher.exe`. The program reads the model list from the folder it starts in (`AppContext.BaseDirectory` in `src/RedivivaFlasher/MainViewModel.cs` in the [Rediviva Flasher](https://github.com/QQh0st/Rediviva-Flasher) repo).
3. Start `RedivivaFlasher.exe`. Windows asks for administrator rights, because a raw disk write needs them. If it was not elevated, a banner stays on screen and the erase and repair buttons stay off.

Windows SmartScreen may show "Windows protected your PC" the first time, because the flasher is not code-signed yet. Choose **More info**, then **Run anyway**.

## Flash the card

1. Pick the model. If unsure, check the name on the device or its box.
2. Pick the panel when the model has more than one. A model with one panel skips that screen.
3. Pick LPDDR3/DDR3 or DDR4. Pick DDR4 unless an earlier flash already showed yours is LPDDR3/DDR3.
4. Choose the Rediviva `.img.gz` file. There is one image, and it is not chosen by memory type.
5. Choose the card. Only removable disks are listed, and the system disk never is. Unplug any other card you want to keep.
6. Type `yeah man, I wanna do it`, then click the erase button. Enter does not start the erase.
7. After the read-back check matches, apply the model, panel, and memory.

If the handheld does not boot, the **"It didn't boot"** tab is a short wizard. It reads the card first, then asks what happened. Each answer shows only the next step that answer needs:

- No power light: one screen that switches to the other memory type. It does not ask which handheld or panel.
- The light comes on but the screen stays black or is garbled: pick the handheld and, when the model has more than one panel, the panel. This writes `dtb.img` only.
- The buttons do the wrong things: the same screen steps. Some handhelds look alike and share a board, and picking the wrong one of a pair is the usual cause.
- Move the card to a different handheld: pick the handheld, the panel when there is more than one, and the memory. DDR4 is already selected. Not sure uses DDR4. DDR3 can be set in the same pass as the screen.

The last step shows what is on the card now beside what will be written. Apply changes only the rows that differ. Then put the card back in the handheld and turn it on.

Source: [Rediviva Flasher README](https://github.com/QQh0st/Rediviva-Flasher), version 0.4.

## First boot

1. Put the card in the handheld. Hold the power button until the power light comes on.
2. The first boot has additional first-time setup that will take around 1 minute and will restart once before getting to the UI. All future boots should be around 15 seconds on high quality micro sd cards. Leave it on.
3. The boot splash is a blooming pink Lewisia rediviva flower. It plays for about 8 seconds and holds its last frame until the launcher takes over (PR #33).
4. The launcher opens on the home screen: Recents, Favorites, Games, and Settings (`system.cfg` `boot=onion-launcher`; Default theme home icons, PR #41).

On a PC, the card's boot partition shows up as `REDIVIVA` ([distributions/Rediviva/options](../distributions/Rediviva/options), `DISTRO_BOOTLABEL`).

## Adding games

Games go under `/storage/roms`, one folder per system (for example `roms/gb`, `roms/gba`, `roms/snes`). The `REDIVIVA` partition a PC shows holds only boot files, so do not put games there. Ways to copy them:

- A second card in the TF2 slot, formatted exFAT. Every supported model has two card slots. Boot once with it inserted and Rediviva creates the `roms` folders on it.
- Over the network: the Samba share `games-roms` (below).
- From Linux: the ext4 `STORAGE` partition of the OS card, under `games-internal/roms`.

Details, including BIOS files, box art, and backing up saves: [projects/Rediviva/packages/ui/onion-launcher/docs/rg35xx-pro-guide.md](../projects/Rediviva/packages/ui/onion-launcher/docs/rg35xx-pro-guide.md). That guide is written for the RG35XX Pro.

## SSH and Samba

Both are off on a fresh card ([projects/Rediviva/packages/rediviva/config/system/configs/system.cfg](../projects/Rediviva/packages/rediviva/config/system/configs/system.cfg): `ssh.enabled=0`, `samba.enabled=0`). The handheld needs a Wi-Fi connection first.

1. On the handheld, open Settings, then Services.
2. Turn on SSH, Samba, or both.

The Services screen also shows the current root password and can generate a new one (PR #26).

### SSH

- User: `root`
- Password on a fresh card: `Rediviva` (capital R)

```bash
ssh root@<handheld-ip>
```

The fresh-card password comes from `ROOT_PASSWORD` in [distributions/Rediviva/options](../distributions/Rediviva/options) and `root.password` in `system.cfg`. If you change it, the new password also applies to Samba.

### Samba

From Windows File Explorer, open `\\<handheld-ip>\`. The server name shown is `Rediviva`. The shares are defined in [projects/Rediviva/packages/network/samba/config/smb.conf](../projects/Rediviva/packages/network/samba/config/smb.conf):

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
