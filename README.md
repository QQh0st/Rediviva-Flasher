# Rediviva Flasher

Rediviva Flasher writes a Rediviva image to an SD card and finishes the step that otherwise has to be done by hand.

A fresh card does not boot until `dtb.img` is on the FAT boot partition. The program flashes the `.img.gz` file, reads the card back, then copies the device tree for the model and panel you chose and makes the bootloader match the DDR3 overlay line. DDR3 and DDR4 are different images.

If the handheld does not boot, the **It didn't boot** tab can change those boot files without writing the image again.

- No power light, or nothing at all: switch DDR3 and DDR4. The other image supplies the bootloader.
- Power light on, but the screen is black or garbled: copy the other panel's device tree.
- Buttons wrong: copy the device tree of the model that shares a board with this one.

It is a Windows x64 program for 640×480 Allwinner H700 handhelds. The screen text is written out in [docs/DESIGN.md](docs/DESIGN.md).

## Safety

The program lists removable disks only. The system disk is never listed. Nothing is written until you type the disk name exactly. A disk larger than 512 GB (512 × 1000 × 1000 × 1000 bytes) also needs the extra checkbox. The app manifest asks Windows for administrator rights, because a raw write needs them.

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

1. Pick the name printed on the case.
2. Pick the panel. If you are not sure, leave Original.
3. Pick DDR3 or DDR4.
4. Choose the `.img.gz` file. The built names are `H700-DDR3.img.gz` and `H700-DDR4.img.gz`.
5. Choose the card. Unplug any card you want to keep.
6. Type the disk name, then click the erase button. Enter does not erase the card.
7. After the check matches, apply the model and panel.

Put the card in the handheld and turn it on. The first boot resizes storage. Leave it on until the launcher is on screen.

## devices.json

The model list, panel names, and device-tree file names live in `devices.json` at the root of this repo. The program reads that file from the folder it starts in. A later Rediviva release can replace the file. This version reads version 1 of the file.

## Credits

The Windows raw-disk path follows [ROCKNIX ImageBurner](https://github.com/ROCKNIX/ImageBurner) (GPL-2.0): list removable disks, skip the system disk, lock and dismount volumes, then write the physical disk. File headers on the adapted code say so.

The FAT boot partition is edited with [LTRData.DiscUtils.Fat](https://www.nuget.org/packages/LTRData.DiscUtils.Fat) (MIT). The device-tree file names are longer than 8.3, which the original DiscUtils FAT package does not accept.

The window is [Avalonia UI](https://github.com/AvaloniaUI/Avalonia) (MIT).

Rediviva is based on ROCKNIX. The card layout comes from that image build: the bootloader is written at 8 KiB, and the FAT partition labeled `ROCKNIX` starts at 16 MiB.

## License

GPL-2.0-only. See [LICENSE](LICENSE).
