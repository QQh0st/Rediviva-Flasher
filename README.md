# Rediviva Flasher

New here? Follow the [step-by-step guide with pictures](docs/flashing.md).

Rediviva Flasher writes the Rediviva image to a micro SD card and sets the boot files for a 640×480 Allwinner H700 handheld. It runs on Windows and on Linux.

![Choose the handheld](docs/images/flash-a-card/01-choose-handheld.png)

## Handhelds

- RG35XX Pro
- RG40XX V
- RG40XX H
- RG35XX SP
- RG28XX
- RG35XX (2024)
- RG35XX H
- RG35XX Plus

RG35XX Pro and RG28XX have one panel. The others have an original panel and a later one (Rev6 or v2). Some pairs share a board, and the program cannot tell them apart: RG35XX Pro and RG35XX H, RG40XX V and RG40XX H, RG28XX and RG35XX Plus. Use the name on the case.

## Memory

These handhelds shipped with DDR4, and a few have been reported with LPDDR3/DDR3. Rediviva publishes one image, built for DDR4. Pick DDR4 unless an earlier flash already showed yours is LPDDR3/DDR3. Choosing LPDDR3/DDR3 writes the DDR3 bootloader and its overlay line onto that same image. If the power LED does not come on, the "It didn't boot" tab can switch to LPDDR3/DDR3 without flashing the card again.

## Linux

Download `RedivivaFlasher-0.4.0-linux-x64.AppImage` and the `.sha256` file beside it from the [releases](https://github.com/QQh0st/Rediviva-Flasher/releases).

```bash
chmod +x RedivivaFlasher-0.4.0-linux-x64.AppImage
sha256sum -c RedivivaFlasher-0.4.0-linux-x64.AppImage.sha256
```

The line from `sha256sum -c` should end in `OK`. The runtime inside this AppImage is linked statically, so libfuse2 does not have to be installed. Newer Ubuntu releases leave that library out, and an older AppImage will not start without it. If this file still cannot mount, run:

```bash
./RedivivaFlasher-0.4.0-linux-x64.AppImage --appimage-extract-and-run
```

Writing a card asks for your password through `pkexec` and polkit. The window stays your user. If `pkexec` is not installed, or no polkit agent is running, the write buttons stay off.

## Doing it by hand

A card written by a plain image writer, such as balenaEtcher or Raspberry Pi Imager, does not get the model, panel, and memory files the handheld needs, so it does not boot. Rediviva Flasher is highly recommended, but for the skilled, it can be done manually by following [these steps](docs/manual-flashing.md) in PowerShell/Terminal.

## License

GPL-2.0-only. See [LICENSE](LICENSE).
