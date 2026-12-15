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

**[inferred]** The short line under the title, on every screen. The Windows build says `Version 0.5. Windows. For 640×480 H700 handhelds.` The Linux build says `Version 0.5. Linux. For 640×480 H700 handhelds.`

**[inferred]** If the process cannot write a card, a banner stays visible and the flash and repair buttons stay off. On Windows the banner is `This program needs administrator rights. Windows only allows a raw write to the card from an elevated program.` The app manifest asks for elevation, so a normal double-click should already be elevated. On Linux the window stays the normal user. The banner is `Writing the card needs pkexec from polkit. It was not found, so the write buttons stay off. The window itself does not run as root.` It shows when `pkexec` is not on `PATH`.

## Flash a card

The flash tab is one step at a time. Back returns to the previous step and keeps the answers. The steps are Model, Panel, Memory, Image, Card, Confirm, Flash, Verify, Apply, Done. When the selected model has one panel, the Panel step is skipped in both directions and that panel is used.

A compact summary sits at the top right of the wizard content, beside the step heading. It is shown once a model is chosen, and it grows as later choices are made. It is one two-column grid, so every value starts at the same position. The lines are model, panel (only when the model has more than one), memory type, the image file name, and the card. The card is its size and drive, such as `61.9 GB, PHYSICALDRIVE4`, not the reader name. Start over clears those choices, so the summary is empty again.

### 1. Model

Heading: `Which handheld do you have?`

Body: `If you are unsure of your model, please look for it on the device or the box it came in.`

The models are in two columns, with short rows, so the heading stays on screen at the default window size. The same list is used on "It didn't boot".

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

`These handhelds shipped with DDR4, but a few have been reported with LPDDR3/DDR3. Pick DDR4 unless an earlier flash already showed yours is LPDDR3/DDR3. If the power LED doesn't come on, use the "It didn't boot" tab to switch to LPDDR3/DDR3. You won't need to flash the card again.`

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

Body: `This writes the bootloader at 8 KiB, sets the LPDDR3/DDR3 overlay line to match the memory type, and copies the chosen device tree to dtb.img. A fresh card does not boot until dtb.img exists.`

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

This tab repairs a card that was already flashed. It does not write the image again. It is one step at a time, with the same Back and Next placement as Flash a card. Back returns to the previous step that path showed and keeps the answers. A model with one panel skips the panel step in both directions, and that panel is used.

A compact summary sits at the top right, in the same place and style as Flash a card. It is one two-column grid, so every value starts at the same position. It is shown once a card is chosen. The lines are the card (its size and drive, such as `61.9 GB, PHYSICALDRIVE4`), the fix, the handheld, the panel (only when that model has more than one and the path asks for a panel), and the memory. The fix label is `Fix`. Start over clears every choice, so the summary is empty. It does not clear the device catalog.

The words on this tab are **[inferred]** except where a sentence restates a verified rule. The symptom decides which later steps exist. A choice the chosen path does not need is not shown.

### 1. Choose the card

Heading: `Choose the SD card`

Body:

`This changes a card you already flashed. It does not write the image again.`

`Only removable disks are listed. The system disk is never listed. Unplug any card you want to keep.`

The list is the same removable-disk list as the flash tab. Button: `Refresh`.

After a card is picked, the program reads it. While that read is running, the line is `Reading the card…` and Next stays off.

When the read succeeds, a block headed `On the card now` shows the same three rows as the confirm table: `Handheld`, `Panel`, and `Memory`. A single matched model and panel use their display names. A missing `dtb.img` is `missing`. A read that did not match one model is `not matched`. Memory is `LPDDR3/DDR3`, `DDR4`, or `not matched`.

Under those rows, in small grey text:

- `Bootloader: LPDDR3/DDR3 ({sha256})` or `Bootloader: DDR4 ({sha256})` or `Bootloader: not matched ({sha256})`
- `LPDDR3/DDR3 overlay line: present` or `LPDDR3/DDR3 overlay line: absent`
- `dtb.img: {device tree file name}` or `dtb.img: not matched` or `dtb.img: missing`. When more than one file in `device_trees` has the same bytes, the line names each of them, separated by a comma and a space: `dtb.img: a.dtb, b.dtb`.

The bootloader line compares the bytes at offset 8192 with both files in the card's `bootloader/` directory, `H700_DDR3_u-boot-sunxi-with-spl.bin` and `H700_DDR4_u-boot-sunxi-with-spl.bin`. The read is whole 512-byte sectors, then cut to that file's length. Trailing `0x00` bytes inside the file count. A bootloader already seen this session is compared the same way. The longest file that matches wins. When neither file matches, the line is `not matched` plus the hash of the zero-trimmed gap from 8 KiB up to the FAT partition. See Card layout.

The confirm step's `On the card now` column is those same three rows. If the card has no `REDIVIVA` boot partition, or the read fails, that sentence stays on this step and Next stays off. Nothing is written.

Button: `Next`. It stays off until the card has been read.

### 2. What happened?

Heading: `What happened?`

One choice:

- `No power light (the power LED never comes on)`
- `The light comes on but the screen stays black or is garbled`
- `The buttons do the wrong things`
- `I want to move this card to a different handheld`

Buttons: `Back`, `Next`. Next stays off until a choice is selected.

Choosing a different answer clears the handheld, the panel, and the memory from the previous answer, including those lines in the summary. Choosing the same answer keeps them. Back on its own does not clear them.

### 3a. No power light — memory only

This path does not ask for a handheld or a panel. It changes only the bootloader region and the DDR3 overlay line, the same write the flash tab uses for DDR3. `dtb.img` is not touched.

Heading: `Switch the memory`

When the readout names DDR4, the body is `This card is set for DDR4. This switches it to LPDDR3/DDR3. The bootloader and the overlay line change. dtb.img stays as it is.` When the readout names LPDDR3/DDR3, the sentence names those two the other way around. There is no radio button on this screen. Next goes to the confirm table.

When the bootloader did not match, the body is `The memory on this card could not be read. Pick LPDDR3/DDR3 or DDR4. The bootloader and the overlay line change. dtb.img stays as it is.` Both choices are shown and neither is selected. Next stays off until one is picked.

A card with no `bootloader/` directory shows `This card has no bootloader folder. Choose a bootloader file.` The button is `Choose file…`. The dialog title is `Choose a bootloader file`. It accepts a `.img.gz` or a `.bin`. The file is written as the memory this step is switching to. Next stays off until a file is chosen. A current card uses the files in `bootloader/` and does not ask for a file.

Buttons: `Back`, `Next`.

### 3b. Black or garbled screen — screen only

This path writes `dtb.img` only. It does not change the bootloader region or the overlay line.

Heading: `Which handheld do you have?`

Body: `This writes dtb.img. The bootloader is not changed.`

The list is every model, in the same two columns as Flash a card. The model whose device tree is the card's `dtb.img` starts selected, and so does that panel. When the matched files belong to more than one model, which is how a board pair shows up when those trees share bytes (RG35XX Pro and RG35XX H, RG40XX V and RG40XX H, RG28XX and RG35XX Plus), nothing starts selected.

Next goes to the panel step when the model has more than one panel, and skips it when the model has one. Back from the following step skips it the same way.

The panel heading and body are the same as Flash a card: `Which panel do you have?` and `A Rev6 or v2 panel is the same handheld with a later LCD. It is still 640×480. Rediviva Flasher cannot detect the panel.` The panel whose file matches `dtb.img` starts selected. A different handheld starts with no panel selected, and Next stays off until one is picked.

Buttons: `Back`, `Next`.

### 3c. The buttons do the wrong things — screen only

The same steps and the same write as the black or garbled screen. On the handheld step, under the body, one more line:

`Some handhelds look alike and share a board. Picking the wrong one of a pair is the usual cause.`

### 3d. Move to a different handheld — screen and memory

Heading: `Which handheld should this card boot?`

Body: `This sets the screen and the memory for the handheld you pick.`

The handheld list and the panel step follow the screen path, including the skip for a model with one panel and the same preselection. Someone who already knows the handheld needs DDR3 sets the screen and the memory in this one pass.

After the panel step, or after the handheld step when the panel step is skipped:

Heading: `Which memory should this card use?`

Choices, with `DDR4` already selected:

- `DDR4`
- `LPDDR3/DDR3`
- `Not sure`

`Most handhelds are DDR4.`

`Not sure uses DDR4. If the power light doesn't come on, come back and pick "No power light". That is a single screen.`

`Not sure` writes DDR4. A card with no `bootloader/` directory asks for a bootloader file, the same way as the no-power step, when the memory that will be written differs from the card.

Buttons: `Back`, `Next`.

### 4. Confirm

Heading: `Confirm the change`

A table with columns `On the card now` and `After`, and rows `Handheld`, `Panel`, and `Memory`.

`On the card now` comes from the read. A single matched model and panel use their display names. A missing `dtb.img` is `missing`. A read that did not match one model is `not matched`. Memory is `LPDDR3/DDR3`, `DDR4`, or `not matched`.

A row this path will change is shown in the standout color `#E5604D`. A row that stays as it is, including a row the path does not touch, is grey, and its `After` cell is `not changed`. The black or garbled path shows memory as `not changed`. The no-power path shows the handheld and the panel as `not changed`.

When nothing would change, the line is `Nothing on this card would change.` and `Apply` stays off.

A disk larger than 512 GB still needs `This disk is larger than 512 GB. I still want to change it.` There is no confirm phrase.

While the write runs, `DO NOT REMOVE THE CARD` is shown in `#E5604D`, the same line as Flash a card.

`Apply` writes only the rows that change. Memory is written and checked first. The screen copies the chosen `device_trees` file onto `dtb.img`, flushes, and reads `dtb.img` back. The repair fails if that SHA-256 does not match the source file. The failure says `Checking dtb.img. The file read back does not match {file}.` If the memory write already succeeded, the line starts with `The memory was switched.` A screen-only path does not write the bootloader or the overlay line. A memory-only path does not write `dtb.img`. The move path can write both in one pass.

If the write fails, the failure replaces any earlier one and stays on this step. The done step is not shown.

Button: `Apply`. `Back` returns to the memory step, or to the panel step, or to the handheld step when the panel step was skipped.

### 5. Done

Heading: `The card was updated`

One sentence for what was written, then `Put the card back in the handheld and turn it on.`

- Memory only: `The memory type was switched to {memory}.`
- Screen only: `dtb.img was replaced with the {screen} device tree.`
- Both: `The memory was set to {memory} and dtb.img was replaced with the {screen} device tree.`

`{memory}` is `LPDDR3/DDR3` or `DDR4`. `{screen}` is the model name, or the model and the panel when the model has more than one panel.

Button: `Start over`. It returns to the card step and clears the card, the problem, the handheld, the panel, the memory, and any bootloader file. Messages from this run are not kept.

### Repair rules that apply to every path

- The card list is removable disks only, with the same 512 GB extra confirmation.
- A repair does not ask for the confirm phrase. The phrase stays on the flash tab, which erases the card.
- Volumes are locked and dismounted before the write, the same as a flash.
- A repair writes only the bootloader region, `extlinux/extlinux.conf`, or `dtb.img`, and only the parts the symptom allows. The no-power path does not write `dtb.img`. The screen paths do not write the bootloader or the overlay line. Moving a card can write the memory files and `dtb.img` in one pass, memory first. It does not decompress an image onto the card.
- If the FAT label is not `REDIVIVA`, Next stays off. A later write that finds a different label stops with: `This card has no REDIVIVA boot partition. Nothing was changed.`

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
- `pairWith` — the other model's `id` when software cannot tell the two apart, or `null`. The repair wizard does not preselect a model when `dtb.img` matches more than one model, which is how these pairs are treated when the trees share bytes. RG35XX (2024) and RG35XX SP are `null`.
- `warning` — the warning under that model, copied from this document.
- `notes` — one short note for a person editing the file. Not shown in the wizard.
- `verified` — `true` when the device-tree names were found in `config.xml` and `DEVICE-SUPPORT.md`.
- `panels[]` — `id` (`original`, `rev6`, or `v2`), `displayName`, `dtb` (file name only, including `.dtb`), `warning`, `verified`.

`verified: false` is reserved for a name that could not be checked. Every model in this version was checked, so each flag is `true`.

## Platform split

Image decode, FAT edits, detection, the device catalog, and the safety decision live in `RedivivaFlasher.Core`. They take streams and a disk description. They do not call Windows or Linux.

The Windows backend lists disks and opens a write session that has already locked and dismounted volumes. It may follow the shape of ROCKNIX ImageBurner (GPL-2.0): WMI for the disk list, and `CreateFile` plus `FSCTL_LOCK_VOLUME` and `FSCTL_DISMOUNT_VOLUME` before the raw write. Files that adapt that approach say so in the file header.

The Linux backend implements the same interface. It reads `/sys/block` and lists whole disks only. USB card readers are included, and so are built-in SD readers (`mmcblkN`), even when `removable` is 0. A `/sys/block` entry is a symlink into `/sys/devices`, and `device` is a relative symlink from that real directory. The catalog follows those links before it looks for a `usb` parent. Collapsing `..` from the `/sys/block` path walks out of `/sys` and the reader disappears. `mmcblkNboot*` and `mmcblkNrpmb` are not. Loop, ram, zram, dm, md, and optical devices are not. The disk that holds `/` or another system mount is not. The id shown to the user is the stable `/dev/disk/by-id/` name when one exists, otherwise `/dev/<name>`. `OpenForRead` and `OpenForWrite` read that disk again and run `DiskSafety` before use. A write also requires the size and the id to still match what was confirmed. Every mounted partition is unmounted first (`udisksctl unmount` when it is present, otherwise `umount`). If one of them stays mounted, nothing is written. Raw I/O asks for `O_DIRECT` and sector-aligned buffers. If the device refuses `O_DIRECT`, the stream falls back to buffered I/O and drops the cache before a verifying read. A short bootloader does not tear the last sector: the extra bytes are read, the file is copied over the front, and the tail is written back. The write session ends with `fsync`, then `BLKRRPART`.

The window does not run as root. A write starts this same binary with `pkexec`, passing `--disk-helper` and the path of a private Unix socket. The helper connects as root, checks that the other end is the user who launched `pkexec`, lists the disk itself, and runs `DiskSafety` again. It does not trust the removable or system flags the window sent. Dismissing the password prompt closes `pkexec` and writes nothing. A missing `pkexec`, a missing polkit agent, or a refused password stops the same way, with a message that says nothing was written. A separate helper binary was not added: the AppImage would then have two programs, and the safety code would live in both. udisks2 was not used for the write. It can unmount and it can open a device after a polkit check, and the Linux backend does call `udisksctl unmount` when that tool is on `PATH`, but the image write is a long raw copy that is easier to keep in this short-lived process. An AppImage is started again with `--appimage-extract-and-run`, because the mounted AppImage is owned by the user and `pkexec` cannot run the file inside it. macOS is not included.

## Out of scope

Reading or backing up a stock card, detecting DDR from boot0, code signing, and downloading an image from a release feed.
