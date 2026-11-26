# Rediviva Flasher

Rediviva Flasher writes a Rediviva image to an SD card and finishes the step that otherwise has to be done by hand.

A fresh card does not boot until `dtb.img` is on the FAT boot partition. The program flashes the `.img.gz` file, reads the card back, then copies the device tree for the model and panel you chose and makes the bootloader match the DDR3 overlay line. The memory step of the wizard decides LPDDR3/DDR3 or DDR4. The image file name is not used.

If the handheld does not boot, the **It didn't boot** tab can change those boot files without writing the image again.

- No power light, or nothing at all: switch LPDDR3/DDR3 and DDR4. The other image supplies the bootloader. You say which memory that file matches.
- Power light on, but the screen is black or garbled: copy the other panel's device tree.
- Buttons wrong: copy the device tree of the model that shares a board with this one.

It is a Windows x64 program for 640×480 Allwinner H700 handhelds. The screen text is written out in [docs/DESIGN.md](docs/DESIGN.md). Version 0.2.

## Safety

The program lists removable disks only. The system disk is never listed. Nothing is written until you type `yeah man, I wanna do it`. The match ignores case and spaces at either end. A disk larger than 512 GB (512 × 1000 × 1000 × 1000 bytes) also needs the extra checkbox. The app manifest asks Windows for administrator rights, because a raw write needs them.

## Write path

The image is decompressed in 16 MiB chunks. Each chunk is a multiple of 4096 bytes. While one chunk is written, the next chunk is read and decompressed into a second buffer. The physical disk is opened with `FILE_FLAG_NO_BUFFERING` and without `FILE_FLAG_WRITE_THROUGH`, then flushed once when the image is finished. A write that already covers whole sectors is sent straight to the disk. Volumes on that disk are locked and dismounted first, found by disk number through `MSFT_Partition`. A disk with no volumes has nothing to dismount.

Host tests check that the writer emits full chunks until a short tail, and that the progress line smooths a speed spike. They do not measure a card. The timing below is the requirement, and it has not been re-tested on Windows hardware.

A full flash of the same image, card, and reader that previously took 5:59 should finish in under 2 minutes. About 45 seconds, which is what Raspberry Pi Imager takes on that hardware, is a stretch goal. This change does not add a second writer or a driver to chase that number.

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
6. Type `yeah man, I wanna do it`, then click the erase button. Enter does not erase the card.
7. After the check matches, apply the model and panel.

Put the card in the handheld and turn it on by holding the power button until the power LED illuminates. The first boot resizes storage. Leave it on until you see a blooming pink flower.

## Windows test checklist

These still need a run on Windows, elevated, against a real card. Host tests do not cover them.

- Flash time. A full write should finish in under 2 minutes on the card that previously took 5:59.
- Progress. The line should read like `16 MB of 2.0 GB (1%)`, with MB/s and time remaining, without the speed jumping on every chunk.
- Confirm phrase. `yeah man, I wanna do it` allows the erase. A different line does not. Extra spaces and any letter case still match.
- Error path. Pull the card during the write. The message should name the step, for example writing at a given size, and it should not be a bare "Not found".
- `REDIVIVA` label. Apply and repair accept a FAT boot partition labeled `REDIVIVA`. A `ROCKNIX` label is refused.
- Boot. An RG35XX Pro with the DDR4 choice, and an RG35XXSP with the LPDDR3/DDR3 choice, should boot from the card.

## devices.json

The model list, panel names, and device-tree file names live in `devices.json` at the root of this repo. The program reads that file from the folder it starts in. A later Rediviva release can replace the file. This version reads version 1 of the file.

## Credits

The Windows raw-disk path follows [ROCKNIX ImageBurner](https://github.com/ROCKNIX/ImageBurner) (GPL-2.0): list removable disks, skip the system disk, lock and dismount volumes, then write the physical disk. File headers on the adapted code say so. Volume lookup uses the Windows Storage API by disk number rather than an ASSOCIATORS query.

The FAT boot partition is edited with [LTRData.DiscUtils.Fat](https://www.nuget.org/packages/LTRData.DiscUtils.Fat) (MIT). The device-tree file names are longer than 8.3, which the original DiscUtils FAT package does not accept.

The window is [Avalonia UI](https://github.com/AvaloniaUI/Avalonia) (MIT). The icon is original artwork in `src/RedivivaFlasher/Assets/rediviva.ico`, drawn by `tools/make-icon.py`.

Rediviva is based on ROCKNIX. The card layout comes from that image build: the bootloader is written at 8 KiB, and the FAT partition labeled `REDIVIVA` starts at 16 MiB.

## License

GPL-2.0-only. See [LICENSE](LICENSE).
