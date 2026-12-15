# Rediviva Flasher

New here? Follow the [step-by-step guide with pictures](docs/flashing.md).

Rediviva Flasher is a Windows program that writes the Rediviva image to a micro SD card and sets the boot files for a 640×480 Allwinner H700 handheld.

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

## Doing it by hand

[Manual flashing](docs/manual-flashing.md) is the same card layout, for a terminal or for PowerShell.

## License

GPL-2.0-only. See [LICENSE](LICENSE).
