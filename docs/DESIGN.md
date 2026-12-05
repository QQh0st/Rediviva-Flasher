# Rediviva Flasher — wizard design

This document is the on-screen copy and the safety rules for the first Windows wizard. The app implements these strings as written. A sentence marked **[inferred]** is wording this design chose. It is not a sentence copied from the Rediviva tree. Facts with no mark were read from QQh0st/Rediviva branch `cursor/onion-launcher-4e60`, or are rules from the flasher brief.

Sources read for the verified facts:

- `projects/ROCKNIX/config.xml` — the 14 device-tree names, `fdt="dtb.img"`, `fdt_type="fdt"`, and the DDR3 overlay `sun50i-h700-anbernic-rg35xx-2024-ddr3.dtbo`.
- `projects/ROCKNIX/bootloader/mkimage` — bootloader `dd bs=1K seek=8`, and the `extlinux.conf` lines.
- `projects/ROCKNIX/devices/H700/bootloader/update.sh` — `dtb.img` is refreshed from `device_trees/$DT_ID.dtb`, and `vdd-dram` of 1.2 V selects `H700_DDR3_u-boot-sunxi-with-spl.bin` while 1.1 V selects `H700_DDR4_u-boot-sunxi-with-spl.bin`.
- `projects/ROCKNIX/devices/H700/linux/dts/allwinner/` — the out-of-tree trees, including `rocknix-dt-id`.
- `documentation/DEVICE-SUPPORT.md` — model table, one published DDR4 image, and the note that a rev6 or v2 panel is the same handheld with a later 640×480 LCD.
- `distributions/ROCKNIX/options` — `SYSTEM_PART_START=32768` (16 MiB), `DISTRO_BOOTLABEL="ROCKNIX"`, `DISTRO_DISKLABEL="STORAGE"`, `SYSTEM_SIZE=2048`, `STORAGE_SIZE=32`.
- `scripts/mkimage` — MBR (`msdos`) disk, FAT partition via `mformat -v ROCKNIX`, ext4 storage partition, `.please_resize_me` on that partition, then `pigz` to `.img.gz`. The bootloader is written to the disk image, not into the FAT filesystem.
- `projects/ROCKNIX/devices/H700/options` — `PARTITION_TABLE="msdos"`.
- `README.md` — Default theme colors and the statement that the RG35XX Pro is the confirmed handheld.

The four base trees `rg35xx-plus`, `rg35xx-h`, `rg35xx-sp`, and `rg35xx-2024` are not files under `devices/H700/linux/dts/`. `DEVICE-SUPPORT.md` says they ship in the Linux 7.2 tree. Their names are still the names `config.xml` installs onto the card.

## What the wizard is for

A fresh Rediviva card does not boot until `dtb.img` exists on the FAT partition. U-Boot skips the boot entry when that file is missing. The FAT partition already contains `device_trees/*.dtb`, `overlays/*.dtbo`, and both bootloader files. The wizard flashes the one published image, checks the read-back, then does the step a person would otherwise do by hand: copy the chosen tree to `dtb.img`, and make the bootloader and the DDR3 overlay line match the memory choice.

Rediviva publishes one image, built for DDR4. The raw bootloader at 8 KiB in that file is the DDR4 bootloader. The memory step does not select a different image. It chooses which bootloader file from the card's `bootloader/` directory is written at 8 KiB, and whether the DDR3 `FDTOVERLAYS` line is present. A DDR3 choice on that DDR4 image is supported. The device-tree file list is the same either way.

## Window

Title: `Rediviva Flasher`

The window opens on the flash wizard. Two tabs sit at the top for the whole session:

- `Flash a card`
- `It didn't boot`

**[inferred]** The short line under the title, on every screen: `Version 0.4. Windows. For 640×480 H700 handhelds.`

**[inferred]** If the process is not elevated, a banner stays visible: `This program needs administrator rights. Windows only allows a raw write to the card from an elevated program.` The flash and repair buttons stay disabled until the program is elevated. The app manifest asks for elevation, so a normal double-click should already be elevated.

## Flash a card

The flash tab is one step at a time. Back returns to the previous step and keeps the answers. The steps are Model, Panel, Memory, Image, Card, Confirm, Flash, Verify, Apply, Done. When the selected model has one panel, the Panel step is skipped in both directions and that panel is used.

A compact summary sits at the top right of the wizard content, beside the step heading. It is shown once a model is chosen, and it grows as later choices are made. Each line is a short label and a value: model, panel (only when the model has more than one), memory type, the image file name, and the target card. Start over clears those choices, so the summary is empty again.

### 1. Model

Heading: `Which handheld do you have?`

Body: `If you are unsure of your model, please look for it on the device or the box it came in.`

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

There is no "not sure" line on this step. The panel name is the choice.

Body: `A Rev6 or v2 panel is the same handheld with a later LCD. It is still 640×480. Software cannot detect the panel.`

The first two sentences match `DEVICE-SUPPORT.md`. **[inferred]** "Software cannot detect the panel" is the product rule from the brief, restated on screen.

Choices depend on the model:

- RG35XX Pro and RG28XX: one choice, `Original`, already selected. This screen is not shown. Back from the memory screen returns to the model screen.
- RG35XX (2024), RG35XX H, RG35XX Plus: `Original` and `Rev6 panel`.
- RG35XX SP, RG40XX H, RG40XX V: `Original` and `v2 panel`.

Warning under the selected panel:

- Original: `Original panel.`
- Rev6 panel: `Rev6 panel.`
- v2 panel: `v2 panel.`

Buttons: `Back`, `Next`.

### 3. Memory type

Heading: `Which memory does this handheld have?`

Body, as one paragraph. The middle sentence is drawn in `#E5604D` (the `StandoutBrush` resource). The other two sentences use the normal body color.

`These handhelds shipped with DDR4, but a few have been reported with DDR3. Pick DDR4 unless an earlier flash already showed yours is DDR3. If the power LED doesn't come on, use the "It didn't boot" tab to switch to DDR3. You won't need to flash the card again.`

There is no "How to tell" section on this screen. The image file is not chosen here. A DDR3 choice later writes the DDR3 bootloader from the card and adds the overlay line. It does not ask for a second image.

Choices: `LPDDR3/DDR3` and `DDR4`. The internal names stay DDR3 and DDR4.

Buttons: `Back`, `Next`.

### 4. Pick image file

Heading: `Choose the Rediviva image`

Body: `Pick the Rediviva .img.gz file.`

The screen does not mention memory type, and it does not say which bootloader the write uses. The memory choice is applied after the image is written.

The file dialog title is `Choose the Rediviva image` and the filter is `Rediviva image (*.img.gz)`.

The file name is not consulted. The memory step is the decision about the bootloader and the overlay line, not about which file to open.

`scripts/mkimage` appends `-DDR4` and compresses with gzip, so the suffix `.img.gz` is what the file dialog filters on. The published file is `Rediviva-H700.aarch64-YYYYMMDD-DDR4.img.gz`. A renamed file is still valid. The window does not compare the file name to the memory choice. The bootloader at 8 KiB inside that file is recorded as DDR4, even when the wizard will write the DDR3 bootloader afterwards.

A file with no local path shows: `That file has no local path. Choose a file on this computer.`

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

Then: `Type this line to confirm:` and the line `yeah man, I wanna do it`. The match ignores case and surrounding space.

The text box is empty. The name comparison is ordinal and case-sensitive against the name shown on the `Name:` line, with leading and trailing spaces trimmed on both sides.

The button label is `Erase {model} ({size})`. It stays disabled until the phrase matches.

When the disk is larger than 512 GB, a second control appears. The user must also check: `This disk is larger than 512 GB. I still want to erase it.` The erase button stays disabled until the phrase matches and the box is checked. The phrase alone is not enough for a disk that large.

Buttons: `Back`, and the erase button above. There is no default button. Enter does not erase the card.

### 7. Flash

Heading: `Flashing`

While the image is being written, the window shows `DO NOT REMOVE THE CARD` in `#E5604D`. The status line under it is: `Writing the image. Do not remove the card.`

A progress bar shows percent from bytes written against the uncompressed size. Under it, the window shows `X MB of Y GB (N%)`, then a smoothed speed in MB/s and the time remaining. The speed is an exponential average over about three seconds so a single slow chunk does not jump the number. The gzip footer stores that size modulo 4 GiB. The H700 image is a 2048 MiB system partition plus a 32 MiB storage partition plus the 16 MiB offset, so it is under 4 GiB and the footer size is the real size. If a file reports a size that is zero or smaller than the bytes already written, the bar switches to an indeterminate state and the count stays on screen.

There is no cancel button once the first byte is written. **[inferred]** Stopping halfway leaves a card that is not an image, and this version would rather finish or fail than offer that stop.

On failure the status is: `The write failed. The card is incomplete. Flash it again before you use it.`

Buttons on failure: `Back`. Back returns to Confirm. The phrase is cleared.

### 8. Verify

Heading: `Checking the card`

While the card is being checked, the window shows `DO NOT REMOVE THE CARD` in `#E5604D`. That line is hidden once the result is on screen.

Body while reading: `Reading the card back and comparing it to the image.`

Success: `The card matches the image.`

Failure: `The card does not match the image. Do not boot it. Flash it again.`

Both results show `SHA-256: {hex}`. The hash is of the uncompressed image, and the read-back covers that many bytes from the start of the disk. Bytes past the image are not part of the check. The result screen does not add a sentence about the check being the image itself.

Buttons on success: `Apply model and panel`. On failure: `Back`.

### 9. Apply

Heading: `Setting the model, panel, and memory`

Body: `This writes the bootloader at 8 KiB, sets the DDR3 overlay line to match the memory type, and copies the chosen device tree to dtb.img. A fresh card does not boot until dtb.img exists.`

The image that was just written carries the DDR4 bootloader at offset 8 KiB. This step replaces it from the card. `bootloader/H700_DDR3_u-boot-sunxi-with-spl.bin` or `bootloader/H700_DDR4_u-boot-sunxi-with-spl.bin` on the FAT partition is copied to offset 8 KiB. For LPDDR3/DDR3 the line `  FDTOVERLAYS /overlays/sun50i-h700-anbernic-rg35xx-2024-ddr3.dtbo` is inserted immediately after the `FDT /dtb.img` line. For DDR4 that line is removed. Both are read back. The device tree is `device_trees/{name}.dtb` from `devices.json`, copied to `dtb.img` on the FAT partition.

Status lines, in order, each remaining visible:

- `Writing the bootloader…`
- `Updating the boot line…`
- `Copying dtb.img…`
- `The card is ready to boot.`

If `device_trees/{name}.dtb` is missing: `The image has no device tree named {name}. The card was not changed by this step. Flash a current Rediviva image.`

If the FAT partition is missing or its label is not `REDIVIVA`: `This card has no REDIVIVA boot partition. The image is not a Rediviva card. Apply did not change it.` `ROCKNIX` is not accepted.

Buttons on success: `Next`. On failure: `Back`.

### 10. Done

Heading: `The card is ready`

Body:

`Put the card in the handheld and turn it on by holding the power button until you see the power LED illuminate.`

`The first boot has additional first-time setup that will take around 1 minute and will restart once before getting to the UI. All future boots should be around 15 seconds on high quality micro sd cards.`

The resize mark is `.please_resize_me` on the `STORAGE` partition, written by `scripts/mkimage`. **[inferred]** How long that takes, and any logo shown while it happens, are not described in the files read for this design.

Subheading: `What you should see`

- `A charcoal screen, with no background picture.`
- `Ivory text, an orchid pink selection, and champagne gold labels.`
- `A blooming pink flower`

Those colors and the lack of a background picture are the Default theme in the Rediviva README. The done screen does not add a testing claim. The last line of the list is `A blooming pink flower`.

**[inferred]** The last instruction on the screen: `If you never get a picture, open "It didn't boot". Do not flash the card again until you have tried that tab.`

Button: `Start over`. It returns to Model and clears the model, the panel, the memory choice, the image, the card, and the confirm phrase. The choice summary is empty. It does not clear the device catalog.

## It didn't boot

This tab repairs a card that was already flashed. It does not write the image again. Symptom sentences are **[inferred]** except where a sentence restates a verified rule. The brief assigns the three symptoms to three fixes. The words a person sees are this design's.

Heading: `It didn't boot`

Intro: `This changes a card you already flashed. It does not write the image again. Pick what you saw, then pick the card. To move the card to another handheld, set the memory and the screen.`

A readout under the intro, `What this card has now`, is filled after the user picks a card and the program can read it:

- `Bootloader: DDR3 ({sha256})` or `Bootloader: DDR4 ({sha256})` or `Bootloader: not matched ({sha256})`
- `DDR3 overlay line: present` or `DDR3 overlay line: absent`
- `dtb.img: {device tree file name}` or `dtb.img: not matched` or `dtb.img: missing`. When more than one file in `device_trees` has the same bytes, the line names each of them, separated by a comma and a space: `dtb.img: a.dtb, b.dtb`. An unmatched `dtb.img` does not block a repair.

The bootloader line compares the bytes at offset 8192 with both files in the card's `bootloader/` directory, `H700_DDR3_u-boot-sunxi-with-spl.bin` and `H700_DDR4_u-boot-sunxi-with-spl.bin`. The read is whole 512-byte sectors, then cut to that file's length. Trailing `0x00` bytes inside the file count. A bootloader already seen this session is compared the same way. The longest file that matches wins. When neither file matches, the line is `not matched` plus the hash of the zero-trimmed gap from 8 KiB up to the FAT partition. See Card layout.

### Symptom A — no power light, or nothing at all

Choice label: `No power light, or nothing at all`

Explanation: `This switches LPDDR3/DDR3 and DDR4. The bootloader and the overlay line are changed together. The rest of the card, including dtb.img, is left as it is.`

**[inferred]** "Probably wrong" is the wizard's diagnosis. The coupling of bootloader and overlay is a verified rule.

The bootloader comes from the card's own `bootloader/` directory, the same files the flash step uses. The screen asks `Which memory should this card use?` with choices `LPDDR3/DDR3` and `DDR4`.

A card with no `bootloader/` directory is an older image. The screen then says `This card has no bootloader folder. Choose a bootloader file.` The button is `Choose file…`. The dialog title is `Choose a bootloader file`. It accepts a `.img.gz` or a `.bin`. The screen still asks which memory that file's bootloader matches, because a loose file does not say. The published image's bootloader at 8 KiB is the DDR4 bootloader. Choosing DDR3 on a current card uses the `bootloader/` folder and does not ask for a second image.

The card list is the same as the flash tab. There is no confirm phrase. The button is `Switch the memory on {model} ({size})`. It is enabled when a disk and a target memory are picked. An unmatched bootloader does not disable it. If the card already has the memory that was picked, the status line says `This card already has the DDR3 bootloader.` or `This card already has the DDR4 bootloader.` and the button stays enabled. Disks larger than 512 GB still need the extra checkbox, with the text `This disk is larger than 512 GB. I still want to change it.`

Success: `The memory type was switched. Put the card back in the handheld.`

### Symptom B — light on, black or garbled screen

Choice label: `The light is on, but the screen is black or garbled`

Explanation: `This copies the other panel's device tree to dtb.img. The bootloader is not changed.`

**[inferred]** "Probably wrong" is the wizard's diagnosis.

If the model chosen on the flash tab has one panel, or the user picks a one-panel model here: `This model has one panel. Switching panels will not fix it. Check the model, or flash the card again.` No write is offered.

Otherwise the screen offers the other panel only (`Original` or `Rev6 panel` or `v2 panel`). The model warning about the panel is shown here, and not before a symptom is picked. The button is `Copy the {panel} device tree to dtb.img`. No confirm phrase. The button names the disk the same way: the full label is `Copy the {panel} device tree onto {model} ({size})`.

Success: `dtb.img was replaced. Put the card back in the handheld. If the picture is still wrong, the model may be wrong. Try the third symptom.`

**[inferred]** The second sentence of the success text is wizard advice.

### Symptom C — buttons wrong

Choice label: `The buttons are wrong`

Explanation: `These pairs use different device trees: RG40XX H and RG40XX V, RG35XX Plus and RG28XX, RG35XX H and RG35XX Pro. This copies the other model's device tree to dtb.img. The bootloader is not changed.`

**[inferred]** "Probably wrong" is the wizard's diagnosis. The pairs are the product rule.

The offered model is the pair partner when there is one. The panel choice stays in the same family: Rev6 stays Rev6, v2 stays v2, Original stays Original. If the partner has only Original, Original is used.

RG35XX (2024) and RG35XX SP are not in those pairs. For those two, the screen says: `This model is not in a pair the software confuses. Pick the model printed on the case.` It then shows the other seven models. **[inferred]** That sentence is wizard copy. The write still only copies `dtb.img`.

Button: `Copy the {model} device tree onto {disk model} ({size})`. No confirm phrase.

Success: `dtb.img was replaced. Put the card back in the handheld.`

### Move the card to another handheld

**[inferred]** This block sits under the card list once the card has been read. It is how one Rediviva card moves to a different H700 handheld. The three symptoms above stay as they are.

Heading: `Move this card to another handheld`

Body: `Pick the memory, the screen, or both.`

Memory choices are the same radios as symptom A: `Which memory should this card use?`, then `LPDDR3/DDR3` and `DDR4`. After a successful read they start on the memory the bootloader matched. An unmatched bootloader starts with neither selected.

The handhelds are a list, because a card carries every tree. The rows are built from the files in that card's `device_trees/` directory. `devices.json` supplies the model name and the panel name when it lists the file. A file with no entry is a row whose label is the file name, with that same name as its only panel. Panels are radio buttons: `Which panel?` A matching panel starts selected. Picking a different handheld selects its matching panel when the card's `dtb.img` is one of that handheld's files, and the first panel otherwise.

A card with no `bootloader/` directory, and a memory choice that differs from the card, asks for a bootloader file the same way symptom A does. The question is not repeated when symptom A is already showing it.

The button writes only what differs. Its label:

- Memory and screen: `Set {memory} and the {handheld, panel} screen on {disk model} ({size})`
- Memory only: `Switch the memory on {disk model} ({size})`
- Screen only: `Copy the {handheld, panel} device tree onto {disk model} ({size})`
- Nothing differs yet: `Set the memory and the screen on {disk model} ({size})`

`{memory}` is `LPDDR3/DDR3` or `DDR4`. `{handheld, panel}` is the model name and the panel name. When those two labels are the same file name, the label is the file name once.

The button is enabled when a disk is selected and at least one choice differs from the card. A disk larger than 512 GB still needs the checkbox. There is no confirm phrase. An unmatched bootloader or an unmatched `dtb.img` does not disable it once a differing choice is picked. A card with no bootloader folder cannot change memory until a bootloader file is chosen. That does not block a screen-only change.

When the picked memory and screen are already on the card, the button stays disabled and the line under it says `This card already has this memory and screen.` Memory alone, when that is all that is picked and it already matches, says `This card already has this memory.` Screen alone says `This card already has this screen.`

Memory is written first, by the same steps as symptom A, and checked before the screen is touched. The screen copies the chosen `device_trees` file onto `dtb.img` through the FAT volume, flushes, then reads `dtb.img` back. The repair fails if that SHA-256 does not match the source file. The failure says `Checking dtb.img. The file read back does not match {file}.` If the memory step already succeeded, the line starts with `The memory was switched.`

A screen-only change does not write the bootloader or the `FDTOVERLAYS` line. A memory-only change does not write `dtb.img`.

Success when both changed: `The memory and the screen were set. Put the card back in the handheld.` Memory only uses the symptom A success line. Screen only: `dtb.img was replaced. Put the card back in the handheld.`

### Repair rules that apply to every symptom

- The card list is removable disks only, with the same 512 GB extra confirmation.
- A repair does not ask for the confirm phrase. The phrase stays on the flash tab, which erases the card.
- Volumes are locked and dismounted before the write, the same as a flash.
- A repair writes only the bootloader region, `extlinux/extlinux.conf`, or `dtb.img`, depending on the symptom. Moving a card can write the memory files and `dtb.img` in one pass, memory first. It does not decompress an image onto the card.
- If the FAT label is not `REDIVIVA`, the repair stops with: `This card has no REDIVIVA boot partition. Nothing was changed.`

## Card layout

Offsets the code uses:

| Item | Value | Why |
| --- | --- | --- |
| Bootloader | offset 8192 (8 KiB) | `dd bs=1K seek=8` in `mkimage` |
| FAT partition | sector 32768, byte 16777216 (16 MiB) | `SYSTEM_PART_START=32768` |
| FAT label | `REDIVIVA` | The firmware label. The older `ROCKNIX` label from `DISTRO_BOOTLABEL` is not accepted. |
| Partition table | MBR, first partition FAT32, boot flag set | `PARTITION_TABLE=msdos` and `scripts/mkimage` |
| Boot file | `extlinux/extlinux.conf` | `mkimage_extlinux` |
| Kernel line | `  fdt /dtb.img` | `fdt_type="fdt"` and `fdt="dtb.img"`. The letters `fdt` are lowercase in the built file. |
| DDR3 overlay line | `  FDTOVERLAYS /overlays/sun50i-h700-anbernic-rg35xx-2024-ddr3.dtbo` | The `mkimage` script writes the keyword `FDTOVERLAYS` in uppercase, then the overlay name from `config.xml`. |
| Device trees | `device_trees/{name}.dtb` | `update.sh` copies `$DT_ID.dtb` to `dtb.img` |
| Bootloader file names | `H700_DDR3_u-boot-sunxi-with-spl.bin`, `H700_DDR4_u-boot-sunxi-with-spl.bin` | `update.sh` and `mkimage_uboot` |

The flasher treats `fdt` and `FDT` as the same keyword, and `fdtoverlays` in any letter case as the overlay keyword. It does not rewrite the `fdt` line. It only adds or removes the DDR3 overlay line.

Adding the line inserts `  FDTOVERLAYS /overlays/sun50i-h700-anbernic-rg35xx-2024-ddr3.dtbo` after the `APPEND` line of the first label, which is where `mkimage` places it. If there is no `APPEND` line, the line is appended to the file. Removing the line deletes every line whose keyword is `FDTOVERLAYS` and whose path is that overlay. Other overlay lines, if a later image adds them, are left alone.

Bootloader length. The image file is created from zeros, and the bootloader is written at 8 KiB with `conv=fsync,notrunc`. The FAT partition is copied in at sector 32768, so the gap after the bootloader file is zeros. Identification reads whole 512-byte sectors from offset 8192 and keeps exactly the length of each file in `bootloader/`. The extra bytes in the last sector are padding and are not compared. A bootloader file may end in `0x00`; those bytes are part of the file. The zero-trimmed gap, from 8 KiB up to the FAT partition, is used only for the hash shown when neither file matches, and for deciding how much of a previous longer bootloader to erase on write.

When a new bootloader is shorter than the bytes it replaces, the writer zeros the leftover tail up to the old trimmed length, and never writes at or past the FAT partition.

`dtb.img` is a byte copy of the chosen `device_trees/*.dtb`. Detection hashes `dtb.img` and each file in `device_trees` and reports every file with the same SHA-256. Two files with the same bytes are both the current screen. If `dtb.img` is missing, detection says so. U-Boot will not boot that card. A repair copy flushes the FAT volume and reads `dtb.img` back. The SHA-256 of that read has to match the source file.

The second partition is ext4, label `STORAGE`, and is not mounted or edited by this version.

The FAT edits use LTRData.DiscUtils.Fat, which is the DiscUtils FAT code with long-file-name support. The device tree file names are longer than the 8.3 limit, so the original DiscUtils.Fat package cannot open them. The license of that library is MIT.

## Safety rules

These are enforced in the core library, not only in the window. A caller that skips the window still cannot write a refused disk.

1. Never write a disk that is not removable. Removable means the Windows disk reports a USB interface, a removable media type, or a USBSTOR device id. A fixed disk is refused even if someone passes its path in.
2. Never write the system disk. The system disk is the physical disk that contains the Windows directory. A removable system disk is still refused.
3. A flash erase needs an explicit confirmation for that disk. The confirmation carries the disk path and the phrase `yeah man, I wanna do it`. The phrase match ignores case and surrounding space. A confirmation for one disk cannot authorize another. A repair changes boot files on a card that was already flashed and does not ask for the phrase. It still refuses a different disk, a system disk, and a non-removable disk.
4. A disk larger than 512 GB (512 × 1000³ bytes) also needs the large-disk flag from the extra checkbox. Without it the write is refused.
5. The Windows backend locks and dismounts every volume on the disk before the first write byte, then opens the raw device. If a lock or dismount fails, nothing is written and the volumes are unlocked again.
6. The raw write uses `FILE_FLAG_NO_BUFFERING` and does not set `FILE_FLAG_WRITE_THROUGH`. The image is written in 16 MiB sector-aligned chunks, with the next chunk decompressed while the current one is written. The file is flushed once at the end. A write that already covers whole sectors is not read back first.
7. After a successful write the backend flushes, unlocks the volumes, and asks Windows to re-read the partition table.
8. Apply and repair refuse a FAT filesystem whose volume label is not `REDIVIVA`, and refuse a first partition that does not start at byte 16777216. A card with a different layout is left untouched.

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
