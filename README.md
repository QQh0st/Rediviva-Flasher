# Rediviva Flasher

Rediviva Flasher writes a Rediviva image to an SD card and finishes the step that otherwise has to be done by hand.

A fresh card does not boot until `dtb.img` is on the FAT boot partition. The program flashes the `.img.gz` file, reads the card back, then copies the device tree for the model and panel you chose and makes the bootloader match the DDR3 overlay line. The memory step of the wizard decides LPDDR3/DDR3 or DDR4. The image file name is not used.

If the handheld does not boot, the **It didn't boot** tab can change those boot files without writing the image again. The same tab can move one card to another H700 handheld by setting the memory and the screen together.

- No power light, or nothing at all: pick LPDDR3/DDR3 or DDR4. The bootloader file already on the card is written to 8 KiB. An image file is used only when the card has no `bootloader` folder.
- Power light on, but the screen is black or garbled: copy the other panel's device tree.
- Buttons wrong: copy the device tree of the model that shares a board with this one.
- Another handheld: set the memory and the screen. The button writes only what differs from the card.

It is a Windows x64 program for 640×480 Allwinner H700 handhelds. The screen text is written out in [docs/DESIGN.md](docs/DESIGN.md). Version 0.4. One image is flashed. The memory step copies `bootloader/H700_DDR3_u-boot-sunxi-with-spl.bin` or `bootloader/H700_DDR4_u-boot-sunxi-with-spl.bin` from the card to offset 8 KiB and sets the overlay line to match.

## One card, another handheld

The memory and the screen are different files. The bootloader at 8 KiB and the DDR3 overlay line have to match the handheld's memory. `dtb.img` on the REDIVIVA partition has to be that handheld's device tree. A card can power on with the right memory and still show a blank screen when `dtb.img` is left over from another model.

Pick the card, then pick the memory and the screen. The choices come from that card's `device_trees/` folder. A name and panel in `devices.json` are shown when the file is listed there. Any other file is shown by its file name. Device trees change between releases, so this program does not keep its own list or its own hashes.

The button writes only what differs, memory first. That step is the same memory switch as above: the bootloader at 8 KiB, then the DDR3 `FDTOVERLAYS` line. The screen step copies the chosen file onto `dtb.img`, flushes, and reads `dtb.img` back. The copy fails if that SHA-256 does not match the source file. A screen-only change does not touch the bootloader or the overlay line. A memory-only change does not touch `dtb.img`.

If `dtb.img` matches none of the files, the readout says `not matched`. That does not block the repair. If the card already matches the memory and the screen you picked, the window says so. The repair does not ask for the confirm phrase. A disk larger than 512 GB still needs the extra checkbox.

The tree has to already be on the card. This step does not flash a new image. Software still cannot tell the paired models apart. Use the name on the case.

## Safety

The program lists removable disks only. The system disk is never listed. Nothing is written until you type `yeah man, I wanna do it`. The match ignores case and spaces at either end. A disk larger than 512 GB (512 × 1000 × 1000 × 1000 bytes) also needs the extra checkbox. The app manifest asks Windows for administrator rights, because a raw write needs them.

## Write path

The image is decompressed in 16 MiB chunks. Each chunk is a multiple of 4096 bytes. While one chunk is written, the next chunk is read and decompressed into a second buffer. The physical disk is opened with `FILE_FLAG_NO_BUFFERING` and without `FILE_FLAG_WRITE_THROUGH`, then flushed once when the image is finished. A write that already covers whole sectors is sent straight to the disk. Volumes on that disk are locked and dismounted first, found by disk number through `MSFT_Partition`. A disk with no volumes has nothing to dismount.

Host tests check that the writer emits full chunks until a short tail, and that the progress line smooths a speed spike. They do not measure a card. The timing below is the requirement, and it has not been re-tested on Windows hardware.

On the card that previously took 5:59, a 0.2 run wrote the image in 41.93 seconds and verified it in 24.59 seconds. The write path is unchanged in 0.3. Those times are from that Windows run, not from the host tests.

## Build

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
dotnet build
dotnet test
```

`dotnet build` and `dotnet test` work on Linux. The window opens there, and the write buttons stay off. Raw disk access is implemented for Windows.

To compile the Windows program, including the disk code:

```bash
dotnet build src/RedivivaFlasher/RedivivaFlasher.csproj -r win-x64
```

## Run

On Windows, start `RedivivaFlasher.exe`. If Windows did not elevate it, a banner stays on screen and the erase and repair buttons stay disabled.

Flash a card:

1. Pick the model. If you are unsure, look on the device or the box it came in.
2. Pick the panel.
3. Pick LPDDR3/DDR3 or DDR4.
4. Choose the `.img.gz` file for that memory type.
5. Choose the card. Unplug any card you want to keep.
6. Type `yeah man, I wanna do it`, then click the erase button. Enter does not erase the card. The repair tab does not ask for this line.
7. After the check matches, apply the model, panel, and memory. LPDDR3/DDR3 copies the DDR3 bootloader from the card and adds the overlay line after `FDT /dtb.img`. DDR4 keeps the DDR4 bootloader and leaves that line out.

Put the card in the handheld and turn it on by holding the power button until the power LED illuminates. The first boot resizes storage. Leave it on until you see a blooming pink flower.

## Windows test checklist

Host tests do not boot a handheld. These still need a Windows run.

- Flash with LPDDR3/DDR3 picked, then boot an RG35XX SP.
- Flash with DDR4 picked, then boot an RG35XX Pro.
- Repair switches memory both ways with no confirm phrase and no image file, on a card that has a `bootloader` folder.
- Move a card to another handheld: memory only, screen only, and both. A screen-only change leaves the bootloader alone.
- The done screen and the other steps show each sentence on its own line, with no heading drawn over the line above it.

## devices.json

The model list, panel names, and device-tree file names live in `devices.json` at the root of this repo. The program reads that file from the folder it starts in. A later Rediviva release can replace the file. This version reads version 1 of the file.

## Credits

The Windows raw-disk path follows [ROCKNIX ImageBurner](https://github.com/ROCKNIX/ImageBurner) (GPL-2.0): list removable disks, skip the system disk, lock and dismount volumes, then write the physical disk. File headers on the adapted code say so. Volume lookup uses the Windows Storage API by disk number rather than an ASSOCIATORS query.

The FAT boot partition is edited with [LTRData.DiscUtils.Fat](https://www.nuget.org/packages/LTRData.DiscUtils.Fat) (MIT). The device-tree file names are longer than 8.3, which the original DiscUtils FAT package does not accept.

The window is [Avalonia UI](https://github.com/AvaloniaUI/Avalonia) (MIT). The icon is original artwork in `src/RedivivaFlasher/Assets/rediviva.ico`, drawn by `tools/make-icon.py`.

Rediviva is based on ROCKNIX. The card layout comes from that image build: the bootloader is written at 8 KiB, and the FAT partition labeled `REDIVIVA` starts at 16 MiB.

## License

GPL-2.0-only. See [LICENSE](LICENSE).
