# Rediviva Flasher 0.1 — wizard design

This document is the on-screen copy and the safety rules for the first Windows wizard. The app implements these strings as written. A sentence marked **[inferred]** is wording this design chose. It is not a sentence copied from the Rediviva tree. Facts with no mark were read from QQh0st/Rediviva branch `cursor/onion-launcher-4e60`, or are rules from the flasher brief.

Sources read for the verified facts:

- `projects/ROCKNIX/config.xml` — the 14 device-tree names, `fdt="dtb.img"`, `fdt_type="fdt"`, and the DDR3 overlay `sun50i-h700-anbernic-rg35xx-2024-ddr3.dtbo`.
- `projects/ROCKNIX/bootloader/mkimage` — bootloader `dd bs=1K seek=8`, and the `extlinux.conf` lines.
- `projects/ROCKNIX/devices/H700/bootloader/update.sh` — `dtb.img` is refreshed from `device_trees/$DT_ID.dtb`, and `vdd-dram` of 1.2 V selects `H700_DDR3_u-boot-sunxi-with-spl.bin` while 1.1 V selects `H700_DDR4_u-boot-sunxi-with-spl.bin`.
- `projects/ROCKNIX/devices/H700/linux/dts/allwinner/` — the out-of-tree trees, including `rocknix-dt-id`.
- `documentation/DEVICE-SUPPORT.md` — model table, image names `H700-DDR3` and `H700-DDR4`, and the note that a rev6 or v2 panel is the same handheld with a later 640×480 LCD.
- `distributions/ROCKNIX/options` — `SYSTEM_PART_START=32768` (16 MiB), `DISTRO_BOOTLABEL="ROCKNIX"`, `DISTRO_DISKLABEL="STORAGE"`, `SYSTEM_SIZE=2048`, `STORAGE_SIZE=32`.
- `scripts/mkimage` — MBR (`msdos`) disk, FAT partition via `mformat -v ROCKNIX`, ext4 storage partition, `.please_resize_me` on that partition, then `pigz` to `.img.gz`. The bootloader is written to the disk image, not into the FAT filesystem.
- `projects/ROCKNIX/devices/H700/options` — `PARTITION_TABLE="msdos"`.
- `README.md` — Default theme colors and the statement that the RG35XX Pro is the confirmed handheld.

The four base trees `rg35xx-plus`, `rg35xx-h`, `rg35xx-sp`, and `rg35xx-2024` are not files under `devices/H700/linux/dts/`. `DEVICE-SUPPORT.md` says they ship in the Linux 7.2 tree. Their names are still the names `config.xml` installs onto the card.

## What the wizard is for

A fresh Rediviva card does not boot until `dtb.img` exists on the FAT partition. U-Boot skips the boot entry when that file is missing. The FAT partition already contains `device_trees/*.dtb` and `overlays/*.dtbo`. The wizard flashes the image, checks the read-back, then does the step a person would otherwise do by hand: copy the chosen tree to `dtb.img`, and make the bootloader and the DDR3 overlay line match.

DDR3 and DDR4 images differ in three places: the bootloader at 8 KiB, the DDR3 `FDTOVERLAYS` line, and the file name. The device-tree file list in `config.xml` is the same for both.

## Window

Title: `Rediviva Flasher`

The window opens on the flash wizard. Two tabs sit at the top for the whole session:

- `Flash a card`
- `It didn't boot`

**[inferred]** The short line under the title, on every screen: `Version 0.1. Windows. For 640×480 H700 handhelds.`

**[inferred]** If the process is not elevated, a banner stays visible: `This program needs administrator rights. Windows only allows a raw write to the card from an elevated program.` The flash and repair buttons stay disabled until the program is elevated. The app manifest asks for elevation, so a normal double-click should already be elevated.

## Flash a card

The flash tab is one step at a time. Back returns to the previous step and keeps the answers. The steps are Model, Panel, Memory, Image, Card, Confirm, Flash, Verify, Apply, Done.

### 1. Model

Heading: `Which handheld do you have?`

Body: `Pick the name printed on the device. Rediviva cannot tell some models apart, so the name on the case is what matters.`

**[inferred]** The sentence "the name on the case is what matters" is the instruction this wizard gives. The pairs themselves are a product rule: software cannot tell 40XX H from 40XX V, Plus from 28XX, or H from Pro. The device trees do have distinct `model` and `rocknix-dt-id` values once the right tree is loaded. Nothing in the tree describes a probe that can tell those pairs apart before the user picks.

The list, in this order, with the warning shown under the selected row:

| Display name | Warning shown under the row |
| --- | --- |
| RG35XX Pro | `This model has one panel. Software cannot tell an RG35XX Pro from an RG35XX H. Use the name on the case.` |
| RG40XX V | `This model has an original panel and a v2 panel. Software cannot tell an RG40XX V from an RG40XX H. Use the name on the case.` |
| RG40XX H | `This model has an original panel and a v2 panel. Software cannot tell an RG40XX H from an RG40XX V. Use the name on the case. The v2 panel is a 4.0 inch 640×480 LCD.` |
| RG35XX SP | `This model has an original panel and a v2 panel. Pick the panel on the next screen.` |
| RG28XX | `This model has one panel. The picture is rotated. Software cannot tell an RG28XX from an RG35XX Plus. Use the name on the case.` |
| RG35XX (2024) | `This model has an original panel and a Rev6 panel. Pick the panel on the next screen.` |
| RG35XX H | `This model has an original panel and a Rev6 panel. Software cannot tell an RG35XX H from an RG35XX Pro. Use the name on the case.` |
| RG35XX Plus | `This model has an original panel and a Rev6 panel. Software cannot tell an RG35XX Plus from an RG28XX. Use the name on the case.` |

The 4.0 inch v2 panel and the rotated RG28XX panel are from `DEVICE-SUPPORT.md`. **[inferred]** "Use the name on the case" and "Pick the panel on the next screen" are wizard instructions.

Button: `Next`. It stays disabled until a model is selected.

### 2. Panel

Heading: `Which panel do you have?`

The line directly under the heading, exactly: `Not sure? Try Original first.`

Body: `A Rev6 or v2 panel is the same handheld with a later LCD. It is still 640×480. Software cannot detect the panel.`

The first two sentences match `DEVICE-SUPPORT.md`. **[inferred]** "Software cannot detect the panel" is the product rule from the brief, restated on screen.

Choices depend on the model:

- RG35XX Pro and RG28XX: one choice, `Original`, already selected. Extra line: `This model has one panel. Continue.`
- RG35XX (2024), RG35XX H, RG35XX Plus: `Original` and `Rev6 panel`.
- RG35XX SP, RG40XX H, RG40XX V: `Original` and `v2 panel`.

Warning under the selected panel:

- Original: `Start here if you are not sure.` **[inferred]**
- Rev6 panel: `Use this if you know this unit has the Rev6 panel.` **[inferred]**
- v2 panel: `Use this if you know this unit has the v2 panel.` **[inferred]**

Buttons: `Back`, `Next`.

### 3. Memory type

Heading: `Which memory does this handheld have?`

Body:

`These models shipped with either DDR3 or DDR4. You need the image that matches the memory. The bootloader and the DDR3 overlay line must match each other. If they do not, the handheld does not boot.`

How to tell, as three bullets under the heading `How to tell`:

- `The image file is named H700-DDR3 or H700-DDR4. Pick the file that matches the handheld.`
- `After a successful boot the device reports DRAM voltage. 1.2 V means DDR3. 1.1 V means DDR4.`
- `If the handheld has never booted Rediviva, it has no on-screen way to show the memory type. Pick one image. If the repair tab's first symptom matches what you see, switch DDR there instead of flashing the whole card again.`

The file names, the voltage rule, and "both RAM types shipped on these models" are from the tree. **[inferred]** The third bullet is the wizard's advice. No sticker, menu, or board print in the tree tells a person the memory type before the first successful boot.

Choices: `DDR3` and `DDR4`.

Buttons: `Back`, `Next`.

### 4. Pick image file

Heading: `Choose the Rediviva image`

Body: `Pick the .img.gz file for the memory type you selected. A DDR3 image and a DDR4 image differ in the bootloader, the DDR3 overlay line, and the file name.`

The file dialog title is `Choose the Rediviva image` and the filter is `Rediviva image (*.img.gz)`.

When DDR3 is selected, the hint is: `The file name should contain DDR3. The built file is H700-DDR3.img.gz.`

When DDR4 is selected, the hint is: `The file name should contain DDR4. The built file is H700-DDR4.img.gz.`

`scripts/mkimage` appends the subdevice (`DDR3` or `DDR4`) and compresses with gzip, so the suffix `.img.gz` is verified. `DEVICE-SUPPORT.md` names the two files `H700-DDR3` and `H700-DDR4`. **[inferred]** Treating "the name contains DDR3 or DDR4" as a check is a wizard rule. A renamed file can still be valid. If the name does not contain the chosen type, the screen shows:

`This file name does not say DDR3.` or `This file name does not say DDR4.`

and `The bootloader inside the file is what gets written. Go back if this is the wrong memory type.`

**[inferred]** That warning sentence is wizard copy. Next stays enabled, because the name is not a signature.

Buttons: `Back`, `Choose image…`, `Next`. Next stays disabled until a file is chosen.

### 5. Pick card

Heading: `Choose the SD card`

Body: `Only removable disks are listed. The system disk is never listed. Unplug any card you want to keep.`

**[inferred]** "Unplug any card you want to keep" is wizard advice.

Each row shows the disk model, the size, and the system path, for example `Generic Flash Disk — 32 GB — \\.\PHYSICALDRIVE2`. **[inferred]** The example model string is illustrative. Windows supplies the real model.

An empty list says: `No removable disk was found. Insert the card and choose Refresh.`

A removable disk larger than 512 GB is still listed. Its row adds: `Larger than 512 GB. You will have to confirm this disk again.`

512 GB means 512 × 1000 × 1000 × 1000 bytes. SD cards are sold in decimal gigabytes. A disk of exactly that size does not need the extra confirmation. A larger disk does.

Buttons: `Refresh`, `Back`, `Next`. Next stays disabled until a listed disk is selected.

Fixed disks and the system disk are not listed. See Safety rules.

### 6. Confirm

Heading: `Confirm this card`

Body: `Everything on this card will be erased.`

The disk is repeated in its own block, one fact per line:

```
Name: {model}
Size: {size}
Path: {system path}
```

Then: `Type the disk name exactly.`

The text box is empty. The name comparison is ordinal and case-sensitive against the name shown on the `Name:` line, with leading and trailing spaces trimmed on both sides.

The button label is `Erase {model} ({size})`. It stays disabled until the typed name matches.

When the disk is larger than 512 GB, a second control appears. The user must also check: `This disk is larger than 512 GB. I still want to erase it.` The erase button stays disabled until the name matches and the box is checked. This is the extra confirmation. The typed name alone is not enough for a disk that large.

Buttons: `Back`, and the erase button above. There is no default button. Enter does not erase the card.

### 7. Flash

Heading: `Flashing`

Status line while writing: `Writing the image. Do not remove the card.`

A progress bar shows percent from bytes written against the uncompressed size. The gzip footer stores that size modulo 4 GiB. The H700 image is a 2048 MiB system partition plus a 32 MiB storage partition plus the 16 MiB offset, so it is under 4 GiB and the footer size is the real size. If a file reports a size that is zero or smaller than the bytes already written, the bar switches to an indeterminate state and the count of bytes written stays on screen.

There is no cancel button once the first byte is written. **[inferred]** Stopping halfway leaves a card that is not an image, and this version would rather finish or fail than offer that stop.

On failure the status is: `The write failed. The card is incomplete. Flash it again before you use it.`

Buttons on failure: `Back`. Back returns to Confirm. The typed name is cleared.

### 8. Verify

Heading: `Checking the card`

Body while reading: `Reading the card back and comparing it to the image.`

Success: `The card matches the image.`

Failure: `The card does not match the image. Do not boot it. Flash it again.`

Both results show `SHA-256: {hex}`. The hash is of the uncompressed image, and the read-back covers that many bytes from the start of the disk. Bytes past the image are not part of the check.

Then, on success only: `This check is the image itself. The next step writes dtb.img and may change the boot line. The card will then differ from the file. That is expected.`

Buttons on success: `Apply model and panel`. On failure: `Back`.

### 9. Apply

Heading: `Setting the model, panel, and memory`

Body: `This writes the bootloader at 8 KiB, sets the DDR3 overlay line to match the memory type, and copies the chosen device tree to dtb.img. A fresh card does not boot until dtb.img exists.`

The bootloader bytes come from the image just written, at offset 8 KiB. See Card layout for how the length is chosen. The overlay line is added for DDR3 and removed for DDR4. The device tree is `device_trees/{name}.dtb` from `devices.json`, copied to `dtb.img` on the FAT partition.

Status lines, in order, each remaining visible:

- `Writing the bootloader…`
- `Updating the boot line…`
- `Copying dtb.img…`
- `The card is ready to boot.`

If `device_trees/{name}.dtb` is missing: `The image has no device tree named {name}. The card was not changed by this step. Flash a current Rediviva image.`

If the FAT partition is missing or its label is not `ROCKNIX`: `This card has no ROCKNIX boot partition. The image is not a Rediviva card. Apply did not change it.`

Buttons on success: `Next`. On failure: `Back`.

### 10. Done

Heading: `The card is ready`

Body:

`Put the card in the handheld and turn it on.`

`The storage partition is marked to be resized on first boot. Leave the handheld on until the launcher is on screen.`

The resize mark is `.please_resize_me` on the `STORAGE` partition, written by `scripts/mkimage`. **[inferred]** How long that takes, and any logo shown while it happens, are not described in the files read for this design.

Subheading: `What you should see`

- `A charcoal screen, with no background picture.`
- `Ivory text, an orchid pink selection, and champagne gold labels.`
- `The Rediviva launcher.`

Those colors and the lack of a background picture are the Default theme in the Rediviva README. The README also says the confirmed handheld is the RG35XX Pro, and that the other models are built without a claim that they have been tested. The screen therefore ends with:

`This is the Default theme from the Rediviva tree. The RG35XX Pro is the handheld that tree confirms. The other models are built. This screen does not claim they have been tested.`

**[inferred]** The last instruction on the screen: `If you never get a picture, open It didn't boot. Do not flash the card again until you have tried that tab.`

Button: `Start over`. It returns to Model and clears the image, the card, and the typed confirmation. It does not clear the device catalog.

## It didn't boot

This tab repairs a card that was already flashed. It does not write the image again. Symptom sentences are **[inferred]** except where a sentence restates a verified rule. The brief assigns the three symptoms to three fixes. The words a person sees are this design's.

Heading: `It didn't boot`

Intro: `This changes a card you already flashed. It does not write the image again. Pick what you saw, then pick the card.`

A readout under the intro, `What this card has now`, is filled after the user picks a card and the program can read it:

- `Bootloader: DDR3 ({sha256})` or `Bootloader: DDR4 ({sha256})` or `Bootloader: not matched ({sha256})`
- `DDR3 overlay line: present` or `DDR3 overlay line: absent`
- `dtb.img: {device tree file name}` or `dtb.img: not matched` or `dtb.img: missing`

The bootloader line is a hash match against bootloaders the program has already seen in this session (the image used on the flash tab, or an image picked on this tab) and against any `H700_DDR3_u-boot-sunxi-with-spl.bin` or `H700_DDR4_u-boot-sunxi-with-spl.bin` the user points at. With no reference, the result is `not matched` plus the hash of the bytes at 8 KiB. See Card layout.

### Symptom A — no power light, or nothing at all

Choice label: `No power light, or nothing at all`

Explanation: `The memory type is probably wrong. This switches DDR3 and DDR4. The bootloader and the overlay line are changed together. The rest of the card, including dtb.img, is left as it is.`

**[inferred]** "Probably wrong" is the wizard's diagnosis. The coupling of bootloader and overlay is a verified rule.

The fix needs the other image, because one image contains one bootloader. Prompt: `Choose the other image (.img.gz). The bootloader is read from that file. The file is not written to the card.`

The program reads the bootloader from offset 8 KiB of that file, writes it at offset 8 KiB of the card, and adds or removes the DDR3 overlay line so it matches that bootloader. If the file name says DDR3, the line is added. If it says DDR4, the line is removed. If the name says neither, the screen asks: `Does this image file contain the DDR3 bootloader or the DDR4 bootloader?` with choices `DDR3` and `DDR4`. **[inferred]** That question is wizard copy for a renamed file.

Then the same card list and the same typed confirmation as the flash tab. The button is `Switch the memory on {model} ({size})`. Disks larger than 512 GB need the same extra checkbox, with the text `This disk is larger than 512 GB. I still want to change it.`

Success: `The memory type was switched. Put the card back in the handheld.`

### Symptom B — light on, black or garbled screen

Choice label: `The light is on, but the screen is black or garbled`

Explanation: `The panel is probably wrong. This copies the other panel's device tree to dtb.img. The bootloader is not changed.`

**[inferred]** "Probably wrong" is the wizard's diagnosis.

If the model chosen on the flash tab has one panel, or the user picks a one-panel model here: `This model has one panel. Switching panels will not fix it. Check the model, or flash the card again.` No write is offered.

Otherwise the screen offers the other panel only (`Original` or `Rev6 panel` or `v2 panel`). The button is `Copy the {panel} device tree to dtb.img`. The same typed disk confirmation is required first. The button names the disk the same way: the full label is `Copy the {panel} device tree onto {model} ({size})`.

Success: `dtb.img was replaced. Put the card back in the handheld. If the picture is still wrong, the model may be wrong. Try the third symptom.`

**[inferred]** The second sentence of the success text is wizard advice.

### Symptom C — buttons wrong

Choice label: `The buttons are wrong`

Explanation: `The model is probably wrong. These pairs cannot be told apart in software: RG40XX H and RG40XX V, RG35XX Plus and RG28XX, RG35XX H and RG35XX Pro. This copies the other model's device tree to dtb.img. The bootloader is not changed.`

**[inferred]** "Probably wrong" is the wizard's diagnosis. The pairs are the product rule.

The offered model is the pair partner when there is one. The panel choice stays in the same family: Rev6 stays Rev6, v2 stays v2, Original stays Original. If the partner has only Original, Original is used.

RG35XX (2024) and RG35XX SP are not in those pairs. For those two, the screen says: `This model is not in a pair the software confuses. Pick the model printed on the case.` It then shows the other seven models. **[inferred]** That sentence is wizard copy. The write still only copies `dtb.img`.

Button: `Copy the {model} device tree onto {disk model} ({size})`, after the typed confirmation.

Success: `dtb.img was replaced. Put the card back in the handheld.`

### Repair rules that apply to every symptom

- The card list is removable disks only, with the same 512 GB extra confirmation.
- The typed name must match before any write.
- Volumes are locked and dismounted before the write, the same as a flash.
- A repair writes only the bootloader region, `extlinux/extlinux.conf`, or `dtb.img`, depending on the symptom. It does not decompress an image onto the card.
- If the FAT label is not `ROCKNIX`, the repair stops with: `This card has no ROCKNIX boot partition. Nothing was changed.`

## Card layout

Offsets the code uses:

| Item | Value | Why |
| --- | --- | --- |
| Bootloader | offset 8192 (8 KiB) | `dd bs=1K seek=8` in `mkimage` |
| FAT partition | sector 32768, byte 16777216 (16 MiB) | `SYSTEM_PART_START=32768` |
| FAT label | `ROCKNIX` | `DISTRO_BOOTLABEL` and `mformat -v` |
| Partition table | MBR, first partition FAT32, boot flag set | `PARTITION_TABLE=msdos` and `scripts/mkimage` |
| Boot file | `extlinux/extlinux.conf` | `mkimage_extlinux` |
| Kernel line | `  fdt /dtb.img` | `fdt_type="fdt"` and `fdt="dtb.img"`. The letters `fdt` are lowercase in the built file. |
| DDR3 overlay line | `  FDTOVERLAYS /overlays/sun50i-h700-anbernic-rg35xx-2024-ddr3.dtbo` | The `mkimage` script writes the keyword `FDTOVERLAYS` in uppercase, then the overlay name from `config.xml`. |
| Device trees | `device_trees/{name}.dtb` | `update.sh` copies `$DT_ID.dtb` to `dtb.img` |
| Bootloader file names | `H700_DDR3_u-boot-sunxi-with-spl.bin`, `H700_DDR4_u-boot-sunxi-with-spl.bin` | `update.sh` and `mkimage_uboot` |

The flasher treats `fdt` and `FDT` as the same keyword, and `fdtoverlays` in any letter case as the overlay keyword. It does not rewrite the `fdt` line. It only adds or removes the DDR3 overlay line.

Adding the line inserts `  FDTOVERLAYS /overlays/sun50i-h700-anbernic-rg35xx-2024-ddr3.dtbo` after the `APPEND` line of the first label, which is where `mkimage` places it. If there is no `APPEND` line, the line is appended to the file. Removing the line deletes every line whose keyword is `FDTOVERLAYS` and whose path is that overlay. Other overlay lines, if a later image adds them, are left alone.

Bootloader length. The image file is created from zeros, and the bootloader is written at 8 KiB with `conv=fsync,notrunc`. The FAT partition is copied in at sector 32768, so the gap after the bootloader file is zeros. This version takes the bootloader to be the bytes from offset 8192 up to, but not including, the FAT partition, with trailing `0x00` bytes removed. **Assumption:** a real bootloader file does not end in `0x00`. If one does, the trimmed blob is shorter than the file. Matching against a user-supplied `.bin` uses a prefix compare of the full file length instead, and does not trim.

When a new bootloader is shorter than the bytes it replaces, the writer zeros the leftover tail up to the old trimmed length, and never writes at or past the FAT partition.

`dtb.img` is a byte copy of the chosen `device_trees/*.dtb`. Detection hashes `dtb.img` and each file in `device_trees` and reports the file with the same SHA-256. If `dtb.img` is missing, detection says so. U-Boot will not boot that card.

The second partition is ext4, label `STORAGE`, and is not mounted or edited by this version.

The FAT edits use LTRData.DiscUtils.Fat, which is the DiscUtils FAT code with long-file-name support. The device tree file names are longer than the 8.3 limit, so the original DiscUtils.Fat package cannot open them. The license of that library is MIT.

## Safety rules

These are enforced in the core library, not only in the window. A caller that skips the window still cannot write a refused disk.

1. Never write a disk that is not removable. Removable means the Windows disk reports a USB interface, a removable media type, or a USBSTOR device id. A fixed disk is refused even if someone passes its path in.
2. Never write the system disk. The system disk is the physical disk that contains the Windows directory. A removable system disk is still refused.
3. Never write without an explicit confirmation that names that disk. The confirmation carries the disk path and the typed name. The typed name must equal the disk name. A confirmation for one disk cannot authorize another.
4. A disk larger than 512 GB (512 × 1000³ bytes) also needs the large-disk flag from the extra checkbox. Without it the write is refused.
5. The Windows backend locks and dismounts every volume on the disk before the first write byte, then opens the raw device. If a lock or dismount fails, nothing is written and the volumes are unlocked again.
6. The raw write uses no system write cache (`FILE_FLAG_NO_BUFFERING` and `FILE_FLAG_WRITE_THROUGH`). Buffers handed to that handle are sector aligned.
7. After a successful write the backend flushes, unlocks the volumes, and asks Windows to re-read the partition table.
8. Apply and repair refuse a FAT filesystem whose volume label is not `ROCKNIX`, and refuse a first partition that does not start at byte 16777216. A card with a different layout is left untouched.

The disk list the window shows is already filtered by rules 1 and 2. Rules 1 through 4 run again at the start of Flash, Apply, and every repair write.

## devices.json

The catalog lives at `devices.json` in the repo root for this version. A later Rediviva release may publish the same file. The app reads the copy next to the program, which the project copies to the output directory.

The file has `version` (this version is `1`) and `models`. Each model has:

- `id` — stable model id.
- `displayName` — the list text in the Model step.
- `pairWith` — the other model's `id` when software cannot tell the two apart, or `null`. The repair tab uses this for the buttons-wrong fix. RG35XX (2024) and RG35XX SP are `null`.
- `warning` — the warning under that model, copied from this document.
- `notes` — one short note for a person editing the file. Not shown in the wizard.
- `verified` — `true` when the device-tree names were found in `config.xml` and `DEVICE-SUPPORT.md`.
- `panels[]` — `id` (`original`, `rev6`, or `v2`), `displayName`, `dtb` (file name only, including `.dtb`), `warning`, `verified`.

`verified: false` is reserved for a name that could not be checked. Every model in this version was checked, so each flag is `true`.

## Platform split

Image decode, FAT edits, detection, the device catalog, and the safety decision live in `RedivivaFlasher.Core`. They take streams and a disk description. They do not call Windows.

The Windows program implements a disk backend behind an interface: list disks, and open a write session that has already locked and dismounted volumes. A later Linux backend can implement the same interface. This version does not include that backend, an AppImage, or macOS.

The card writer may follow the shape of ROCKNIX ImageBurner (GPL-2.0): WMI for the disk list, and `CreateFile` plus `FSCTL_LOCK_VOLUME` and `FSCTL_DISMOUNT_VOLUME` before the raw write. Files that adapt that approach say so in the file header.

## Out of scope

Reading or backing up a stock card, detecting DDR from boot0, a Linux backend, an AppImage, code signing, and downloading an image from a release feed.
