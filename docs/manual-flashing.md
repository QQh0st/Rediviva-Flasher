# Manual flashing

Writing to the wrong disk erases it. That includes the computer's own drive. Every block that writes starts by checking which disk is the card. If a block prints in red, do not paste the next one.

These steps are for someone who cannot run Rediviva Flasher, or who wants the same layout written out by hand. The order matches the app: check the download, write the image, set the memory type, copy the panel device tree to `dtb.img`, then verify. `dtb.img` is required on every handheld, including DDR4. A fresh image does not contain it, and U-Boot will not boot the card until it exists.

The image already has the DDR4 bootloader at byte 8192. DDR4 leaves that in place and does not add an overlay line. DDR3 replaces those bytes with `bootloader/H700_DDR3_u-boot-sunxi-with-spl.bin` and adds one line to `extlinux/extlinux.conf`.

These blocks have not been run on a handheld. They were checked on a disk image only, where that was possible.

Paste one block, read what it prints, then paste the next. The first block defines the helpers the later blocks call. Green is good, red is bad, yellow is caution, cyan is what to do next.

## Linux

### Helpers

```bash
good() { printf '\033[32m%s\033[0m\n' "$1"; }
bad() { printf '\033[31m%s\033[0m\n' "$1"; }
caution() { printf '\033[33m%s\033[0m\n' "$1"; }
next() { printf '\033[36m%s\033[0m\n' "$1"; }

# Refuse a partition, the system disk, and anything that is not a USB or SD reader.
# A built-in reader is often RM=0, so the name mmcblkN is accepted on its own.
confirm_card() {
  if [ -z "${CARD:-}" ]; then
    bad "CARD is empty. Set it to the NAME column, such as sdb or mmcblk0."
    bad "Do not continue."
    return 1
  fi
  case "$CARD" in
    *[!a-z0-9]*|loop*|ram*|zram*|dm-*|md*|sr*|nvme*p*|mmcblk*boot*|mmcblk*rpmb*)
      bad "/dev/$CARD is not a whole card. Do not continue."
      return 1
      ;;
  esac
  if [ ! -b "/dev/$CARD" ]; then
    bad "/dev/$CARD is not a disk. Do not continue."
    return 1
  fi
  info=$(lsblk -b -dn -P -o TYPE,SIZE,TRAN,RM,HOTPLUG,NAME,MODEL -- "/dev/$CARD" 2>/dev/null) || {
    bad "lsblk could not read /dev/$CARD. Do not continue."
    return 1
  }
  type=$(printf '%s\n' "$info" | sed -n 's/.*TYPE="\([^"]*\)".*/\1/p')
  size=$(printf '%s\n' "$info" | sed -n 's/.*SIZE="\([^"]*\)".*/\1/p')
  tran=$(printf '%s\n' "$info" | sed -n 's/.*TRAN="\([^"]*\)".*/\1/p')
  name=$(printf '%s\n' "$info" | sed -n 's/.*NAME="\([^"]*\)".*/\1/p')
  model=$(printf '%s\n' "$info" | sed -n 's/.*MODEL="\([^"]*\)".*/\1/p')
  if [ "$type" != "disk" ] || [ "$name" != "$CARD" ]; then
    bad "/dev/$CARD is not a whole disk. Partitions such as sdb1 and mmcblk0p1 are refused."
    bad "Do not continue."
    return 1
  fi
  for mount in / /boot /boot/efi /efi /usr /var /home /opt /nix /snap; do
    src=$(findmnt -n -o SOURCE "$mount" 2>/dev/null || true)
    [ -n "$src" ] || continue
    parent=$(lsblk -no PKNAME "$src" 2>/dev/null | head -n 1)
    [ -n "$parent" ] || parent=$(basename "$src")
    if [ "$parent" = "$CARD" ]; then
      bad "/dev/$CARD holds $mount. That is this computer. Do not continue."
      return 1
    fi
  done
  case "$CARD" in
    mmcblk[0-9]|mmcblk[0-9][0-9]) ;;
    *)
      if [ "$tran" != "usb" ]; then
        bad "/dev/$CARD is not a USB reader or an mmcblk card. Do not continue."
        return 1
      fi
      ;;
  esac
  # 512 GB in the decimal units a card is sold in. Same cutoff as the app.
  if [ "$size" -gt 512000000000 ]; then
    caution "/dev/$CARD is larger than 512 GB ($size bytes). Read the model: $model"
    if [ "${LARGE:-}" != "yes" ]; then
      bad "Set LARGE=yes only after you have checked the name again. Do not continue."
      return 1
    fi
  fi
  if [ "$size" -lt 1000000000 ]; then
    bad "/dev/$CARD is under 1 GB. The image will not fit. Do not continue."
    return 1
  fi
  good "/dev/$CARD is $size bytes. Model: ${model:-unknown}."
  return 0
}
```

### See the disks before the card is inserted

```bash
lsblk -o NAME,SIZE,TYPE,TRAN,RM,HOTPLUG,MOUNTPOINTS,MODEL
next "Insert the card, then paste the next block. A new row is the card."
```

### See the disks after the card is inserted

```bash
lsblk -o NAME,SIZE,TYPE,TRAN,RM,HOTPLUG,MOUNTPOINTS,MODEL
caution "Pick the new whole disk. sdb1 and mmcblk0p1 are partitions. Do not use those."
next "Paste the next block and set CARD, IMAGE, MEMORY, and DTB."
```

### Name the card, the image, the memory, and the panel

Edit the four values. `DTB` is a file name from the table at the bottom of this page. `MEMORY` stays `DDR4` unless you already know this handheld is DDR3.

```bash
CARD=sdb
IMAGE=Rediviva-H700.aarch64-YYYYMMDD-DDR4.img.gz
MEMORY=DDR4
DTB=sun50i-h700-anbernic-rg35xx-pro.dtb
LARGE=no
if confirm_card; then
  next "Run the next block from the folder that contains the image and its .sha256 file."
fi
```

### Check the download

```bash
cd "$(dirname "$IMAGE")" 2>/dev/null || true
base=$(basename "$IMAGE")
if [ ! -f "$base" ] || [ ! -f "$base.sha256" ]; then
  bad "Need $base and $base.sha256 in this folder. Do not continue."
else
  if sha256sum -c "$base.sha256"; then
    good "The download matches $base.sha256."
    next "Run the next block to unmount the card."
  else
    bad "The download does not match. Do not continue."
  fi
fi
```

### Unmount the card

```bash
if confirm_card; then
  fail=0
  for part in /dev/"$CARD"*; do
    [ -b "$part" ] || continue
    [ "$part" = "/dev/$CARD" ] && continue
    err=$(sudo umount "$part" 2>&1) || {
      case "$err" in
        *not\ mounted*) ;;
        *) bad "Could not unmount $part: $err"; fail=1 ;;
      esac
    }
  done
  still=$(lsblk -ln -o MOUNTPOINTS -- "/dev/$CARD" | tr -d '[:space:]')
  if [ "$fail" -ne 0 ] || [ -n "$still" ]; then
    bad "A partition is still mounted. Nothing was written. Do not continue."
  else
    good "No partition of /dev/$CARD is mounted."
    next "Run the next block to write the image. It erases /dev/$CARD."
  fi
fi
```

### Write the image

```bash
if confirm_card; then
  still=$(lsblk -ln -o MOUNTPOINTS -- "/dev/$CARD" | tr -d '[:space:]')
  if [ -n "$still" ]; then
    bad "/dev/$CARD still has a mounted partition. Do not continue."
  elif [ ! -f "$IMAGE" ]; then
    bad "Cannot find $IMAGE. Do not continue."
  else
    caution "Writing $IMAGE to /dev/$CARD. This erases that disk."
    set -o pipefail
    if gunzip -c "$IMAGE" | sudo dd of="/dev/$CARD" bs=4M conv=fsync status=progress; then
      set +o pipefail
      sync
      good "The write finished and sync returned."
      next "Run the next block to read the card back."
    else
      set +o pipefail
      bad "The write failed. Do not continue."
    fi
  fi
fi
```

### Read the card back

This hashes the unpacked image, then hashes the same number of bytes from the start of the card. `dd` may mention a broken pipe. The two hashes are the check.

```bash
if confirm_card; then
  size=$(gunzip -c "$IMAGE" | wc -c | tr -d ' ')
  want=$(gunzip -c "$IMAGE" | sha256sum | awk '{print $1}')
  bs=4194304
  count=$(( (size + bs - 1) / bs ))
  got=$(sudo dd if="/dev/$CARD" bs="$bs" count="$count" status=none | head -c "$size" | sha256sum | awk '{print $1}')
  if [ "$want" = "$got" ]; then
    good "The card matches the image ($size bytes)."
    next "Run the next block to mount the REDIVIVA partition."
  else
    bad "The card does not match the image. Do not continue."
    bad "Download: $want"
    bad "Card:     $got"
  fi
fi
```

### Mount REDIVIVA and list the device trees

```bash
if confirm_card; then
  sudo partprobe "/dev/$CARD" 2>/dev/null || sudo blockdev --rereadpt "/dev/$CARD" 2>/dev/null || sudo partx -u "/dev/$CARD" || true
  part=""
  for dev in /dev/"$CARD"*; do
    [ -b "$dev" ] || continue
    label=$(sudo blkid -s LABEL -o value "$dev" 2>/dev/null || true)
    if [ "$label" = "REDIVIVA" ]; then
      part=$dev
      break
    fi
  done
  if [ -z "$part" ]; then
    bad "No REDIVIVA partition on /dev/$CARD. Do not continue."
  else
    MNT=${MNT:-/mnt/rediviva}
    sudo mkdir -p "$MNT"
    sudo umount "$MNT" 2>/dev/null || true
    if sudo mount -t vfat -o "rw,uid=$(id -u),gid=$(id -g),umask=022" "$part" "$MNT"; then
      good "Mounted $part on $MNT."
      ls -1 "$MNT/device_trees"
      next "Run the next block to copy $DTB onto dtb.img."
    else
      bad "Could not mount $part. Do not continue."
    fi
  fi
fi
```

### Copy the panel device tree to dtb.img

Required for DDR4 and DDR3. The file name is the `dtb` value in the table below.

```bash
src="$MNT/device_trees/$DTB"
if [ ! -f "$src" ]; then
  bad "No $src. Do not continue."
else
  cp -- "$src" "$MNT/dtb.img"
  sync
  a=$(sha256sum "$src" | awk '{print $1}')
  b=$(sha256sum "$MNT/dtb.img" | awk '{print $1}')
  if [ "$a" = "$b" ]; then
    good "dtb.img matches $DTB."
    if [ "$MEMORY" = "DDR3" ]; then
      next "Run the next block to write the DDR3 bootloader."
    else
      next "MEMORY is DDR4. Skip the DDR3 blocks and run the verify block."
    fi
  else
    bad "dtb.img does not match $DTB. Do not continue."
  fi
fi
```

### DDR3 only: write the bootloader

`dd` with `bs=1K` and `seek=8` starts at byte 8192. The file is 666105 bytes, which is 7 bytes short of 1301 sectors (666112 bytes). `dd` stops at the end of the file, so those 7 bytes stay as they were. That is the same result as the app, which reads the sector, overlays the file, and writes the sector back. Do not pad the file with zeros first.

```bash
if [ "$MEMORY" != "DDR3" ]; then
  next "MEMORY is not DDR3. Do not write a bootloader. Run the verify block."
elif ! confirm_card; then
  true
else
  bl="$MNT/bootloader/H700_DDR3_u-boot-sunxi-with-spl.bin"
  len=$(wc -c < "$bl")
  if [ "$len" -ne 666105 ]; then
    bad "$bl is $len bytes, not 666105. Do not continue."
  else
    if sudo dd if="$bl" of="/dev/$CARD" bs=1K seek=8 conv=notrunc,fsync; then
      sync
      good "Wrote the DDR3 bootloader at byte 8192."
      next "Run the next block to add the overlay line."
    else
      bad "The bootloader write failed. Do not continue."
    fi
  fi
fi
```

### DDR3 only: add the overlay line

The line has two leading spaces and is inserted on the line after `FDT /dtb.img`.

```bash
if [ "$MEMORY" != "DDR3" ]; then
  next "MEMORY is not DDR3. Leave extlinux.conf without the overlay line."
else
  conf="$MNT/extlinux/extlinux.conf"
  line='  FDTOVERLAYS /overlays/sun50i-h700-anbernic-rg35xx-2024-ddr3.dtbo'
  tmp=$(mktemp)
  if grep -v 'sun50i-h700-anbernic-rg35xx-2024-ddr3.dtbo' "$conf" | awk -v line="$line" '
    BEGIN { done = 0 }
    {
      print
      if (done == 0 && $1 == "FDT") {
        print line
        done = 1
      }
    }
    END { if (done == 0) exit 2 }
  ' > "$tmp"; then
    cp -- "$tmp" "$conf"
    rm -f "$tmp"
    sync
    good "The overlay line is in extlinux.conf."
    next "Run the verify block."
  else
    rm -f "$tmp"
    bad "extlinux.conf has no FDT line. Do not continue."
  fi
fi
```

### Verify

```bash
if [ "$MEMORY" = "DDR3" ]; then
  bl="$MNT/bootloader/H700_DDR3_u-boot-sunxi-with-spl.bin"
else
  bl="$MNT/bootloader/H700_DDR4_u-boot-sunxi-with-spl.bin"
fi
fail=0
if [ ! -f "$bl" ]; then
  bad "Missing $bl. Do not continue."
  fail=1
else
  tmp=$(mktemp)
  sudo dd if="/dev/$CARD" bs=512 skip=16 count=1301 status=none > "$tmp"
  want=$(sha256sum "$bl" | awk '{print $1}')
  got=$(head -c 666105 "$tmp" | sha256sum | awk '{print $1}')
  rm -f "$tmp"
  if [ "$want" = "$got" ]; then
    good "The bootloader at byte 8192 matches $(basename "$bl")."
  else
    bad "The bootloader at byte 8192 does not match $(basename "$bl"). Do not continue."
    fail=1
  fi
fi
if [ ! -f "$MNT/dtb.img" ] || [ ! -f "$MNT/device_trees/$DTB" ]; then
  bad "dtb.img or the chosen device tree is missing. Do not continue."
  fail=1
else
  a=$(sha256sum "$MNT/device_trees/$DTB" | awk '{print $1}')
  b=$(sha256sum "$MNT/dtb.img" | awk '{print $1}')
  if [ "$a" = "$b" ]; then
    good "dtb.img matches $DTB."
  else
    bad "dtb.img does not match $DTB. Do not continue."
    fail=1
  fi
fi
echo "----- extlinux/extlinux.conf -----"
cat "$MNT/extlinux/extlinux.conf"
if [ "$MEMORY" = "DDR3" ]; then
  if grep -q '  FDTOVERLAYS /overlays/sun50i-h700-anbernic-rg35xx-2024-ddr3.dtbo' "$MNT/extlinux/extlinux.conf"; then
    good "The DDR3 overlay line is present."
  else
    bad "The DDR3 overlay line is missing. Do not continue."
    fail=1
  fi
else
  if grep -q 'sun50i-h700-anbernic-rg35xx-2024-ddr3.dtbo' "$MNT/extlinux/extlinux.conf"; then
    bad "A DDR4 card should not have the DDR3 overlay line. Do not continue."
    fail=1
  else
    good "No DDR3 overlay line."
  fi
fi
if [ "$fail" -eq 0 ]; then
  good "The checks passed."
  next "Unmount with: sudo umount $MNT"
  next "Put the card in the handheld and hold the power button."
fi
```

## Windows PowerShell

Run these in an administrator PowerShell. Windows PowerShell 5.1 and PowerShell 7 both have the cmdlets used here. Paste one block at a time.

The image write takes the disk offline with `Set-Disk -IsOffline $true` before the first byte, so Windows cannot write the card's volumes during the write. The app does the same job with `FSCTL_LOCK_VOLUME` and `FSCTL_DISMOUNT_VOLUME`. Offline is the cmdlet that exists in both shells. This write has not been run on a Windows machine from this guide.

A raw read or write has to move whole 512-byte sectors. The bootloader file is 666105 bytes, so the last sector is short by 7 bytes. The block reads that sector, copies the file over the front of it, and leaves the last 7 bytes as they were. Filling them with zeros would not match the app. On a fresh image those 7 bytes are already zeros, because the image build zero-fills from 8 KiB to the FAT partition and then writes the file over the start. Keeping them still matters when a previous bootloader left something else there.

### Helpers

```powershell
function Say-Good([string]$Message) { Write-Host $Message -ForegroundColor Green }
function Say-Bad([string]$Message) { Write-Host $Message -ForegroundColor Red }
function Say-Caution([string]$Message) { Write-Host $Message -ForegroundColor Yellow }
function Say-Next([string]$Message) { Write-Host $Message -ForegroundColor Cyan }

function Test-CardDisk {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object Security.Principal.WindowsPrincipal($identity)
    if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        Say-Bad "This window is not an administrator PowerShell. Do not continue."
        return $false
    }
    if ($null -eq $DiskNumber -or "$DiskNumber" -eq "") {
        Say-Bad "DiskNumber is empty. Set it from the Number column of Get-Disk. Do not continue."
        return $false
    }
    $disk = Get-Disk -Number $DiskNumber -ErrorAction SilentlyContinue
    if ($null -eq $disk) {
        Say-Bad "Disk $DiskNumber does not exist. Do not continue."
        return $false
    }
    if ($disk.IsSystem -or $disk.IsBoot) {
        Say-Bad "Disk $DiskNumber is this computer's disk. Do not continue."
        return $false
    }
    $bus = [string]$disk.BusType
    if ($bus -ne "USB" -and $bus -ne "SD" -and $bus -ne "MMC") {
        Say-Bad "Disk $DiskNumber bus is $bus, not USB, SD, or MMC. Do not continue."
        return $false
    }
    if ($disk.Size -lt 1000000000) {
        Say-Bad "Disk $DiskNumber is under 1 GB. The image will not fit. Do not continue."
        return $false
    }
    if ($disk.Size -gt 512000000000) {
        Say-Caution "Disk $DiskNumber is larger than 512 GB ($($disk.Size) bytes). $($disk.FriendlyName)"
        if ($LargeDisk -ne "yes") {
            Say-Bad "Set LargeDisk to yes only after you have checked the number again. Do not continue."
            return $false
        }
    }
    Say-Good "Disk $DiskNumber is $($disk.Size) bytes, $($disk.FriendlyName), bus $bus."
    Say-Good "The raw device is \\.\PHYSICALDRIVE$DiskNumber."
    return $true
}
```

### See the disks before the card is inserted

```powershell
Get-Disk | Format-Table Number, FriendlyName, BusType, Size, PartitionStyle, IsBoot, IsSystem -AutoSize
Say-Next "Insert the card, then paste the next block. A new number is the card."
```

### See the disks after the card is inserted

```powershell
Get-Disk | Format-Table Number, FriendlyName, BusType, Size, PartitionStyle, IsBoot, IsSystem -AutoSize
Say-Caution "Use the Number of the new USB, SD, or MMC disk. That number is PHYSICALDRIVE<n>."
Say-Next "Paste the next block and set DiskNumber, Image, Memory, and Dtb."
```

### Name the card, the image, the memory, and the panel

`Dtb` is a file name from the table at the bottom. `Memory` stays `DDR4` unless you already know this handheld is DDR3.

```powershell
$DiskNumber = 2
$Image = "C:\path\Rediviva-H700.aarch64-YYYYMMDD-DDR4.img.gz"
$Memory = "DDR4"
$Dtb = "sun50i-h700-anbernic-rg35xx-pro.dtb"
$LargeDisk = "no"
if (Test-CardDisk) {
    Say-Next "Run the next block to check the download."
}
```

### Check the download

```powershell
$sumPath = "$Image.sha256"
if (-not (Test-Path -LiteralPath $Image) -or -not (Test-Path -LiteralPath $sumPath)) {
    Say-Bad "Need the image and its .sha256 file. Do not continue."
} else {
    $expected = ((Get-Content -LiteralPath $sumPath -TotalCount 1) -split ' ')[0]
    $actual = (Get-FileHash -Algorithm SHA256 -LiteralPath $Image).Hash
    if ($actual -eq $expected) {
        Say-Good "The download matches its .sha256 file."
        Say-Next "Run the next block to write the image. It erases disk $DiskNumber."
    } else {
        Say-Bad "The download does not match. Do not continue."
        Say-Bad "File: $actual"
        Say-Bad "Expected: $expected"
    }
}
```

### Write the image

The buffer is 4 MiB, a multiple of 512. A short final piece is rounded up to the next sector. The bytes past the end of the image in that sector are the bytes that were already there.

```powershell
Add-Type -AssemblyName System.IO.Compression
if (-not (Test-CardDisk)) {
    Say-Bad "Do not continue."
} elseif (-not (Test-Path -LiteralPath $Image)) {
    Say-Bad "Cannot find $Image. Do not continue."
} else {
    Say-Caution "Taking disk $DiskNumber offline and writing $Image. This erases that disk."
    Set-Disk -Number $DiskNumber -IsOffline $true
    $drive = "\\.\PHYSICALDRIVE$DiskNumber"
    $disk = $null
        $imageFile = $null
        $gzip = $null
    $ok = $false
    try {
        $disk = [System.IO.File]::Open($drive, 'Open', 'ReadWrite', 'ReadWrite')
        $imageFile = [System.IO.File]::OpenRead($Image)
        $gzip = New-Object System.IO.Compression.GzipStream(
            $imageFile, [System.IO.Compression.CompressionMode]::Decompress)
        $chunk = 4MB
        $buffer = New-Object byte[] $chunk
        $hash = [System.Security.Cryptography.SHA256]::Create()
        $script:ImageBytes = [int64]0
        while (($n = $gzip.Read($buffer, 0, $chunk)) -gt 0) {
            [void]$hash.TransformBlock($buffer, 0, $n, $null, 0)
            if (($n % 512) -eq 0) {
                $disk.Write($buffer, 0, $n)
            } else {
                $aligned = $n + (512 - ($n % 512))
                $sector = New-Object byte[] $aligned
                $got = $disk.Read($sector, 0, $aligned)
                if ($got -lt $aligned) {
                    throw "The disk ended before the image did."
                }
                $disk.Position = $disk.Position - $aligned
                [Array]::Copy($buffer, 0, $sector, 0, $n)
                $disk.Write($sector, 0, $aligned)
            }
            $script:ImageBytes += $n
        }
        [void]$hash.TransformFinalBlock(@(), 0, 0)
        $disk.Flush()
        $script:ImageHash = [BitConverter]::ToString($hash.Hash).Replace('-', '').ToLowerInvariant()
        $ok = $true
    } catch {
        Say-Bad $_.Exception.Message
        Say-Bad "The write failed. The disk may be only partly written. Do not continue."
    } finally {
        if ($null -ne $gzip) { $gzip.Dispose() }
        if ($null -ne $imageFile) { $imageFile.Dispose() }
        if ($null -ne $disk) { $disk.Dispose() }
        Set-Disk -Number $DiskNumber -IsOffline $false
    }
    if ($ok) {
        Say-Good "Wrote $script:ImageBytes bytes to $drive."
        Say-Next "Run the next block to read those bytes back."
    }
}
```

### Read the image back

```powershell
if (-not (Test-CardDisk)) {
    Say-Bad "Do not continue."
} elseif ($script:ImageBytes -lt 1) {
    Say-Bad "The write block did not record a length. Do not continue."
} else {
    $drive = "\\.\PHYSICALDRIVE$DiskNumber"
    $disk = [System.IO.File]::Open($drive, 'Open', 'Read', 'ReadWrite')
    try {
        $hash = [System.Security.Cryptography.SHA256]::Create()
        $left = [int64]$script:ImageBytes
        $chunk = 4MB
        $buffer = New-Object byte[] $chunk
        while ($left -gt 0) {
            $ask = $chunk
            if ($left -lt $ask) {
                $rem = [int]($left % 512)
                if ($rem -eq 0) { $ask = [int]$left }
                else { $ask = [int]$left + (512 - $rem) }
            }
            $n = $disk.Read($buffer, 0, $ask)
            if ($n -lt $ask) { throw "The card ended early." }
            $use = $ask
            if ($left -lt $ask) { $use = [int]$left }
            [void]$hash.TransformBlock($buffer, 0, $use, $null, 0)
            $left -= $use
        }
        [void]$hash.TransformFinalBlock(@(), 0, 0)
        $got = [BitConverter]::ToString($hash.Hash).Replace('-', '').ToLowerInvariant()
        if ($got -eq $script:ImageHash) {
            Say-Good "The card matches the image ($script:ImageBytes bytes)."
            Say-Next "Run the next block to find the REDIVIVA drive letter."
        } else {
            Say-Bad "The card does not match the image. Do not continue."
            Say-Bad "Written: $script:ImageHash"
            Say-Bad "Read:    $got"
        }
    } catch {
        Say-Bad $_.Exception.Message
        Say-Bad "The read-back failed. Do not continue."
    } finally {
        $disk.Dispose()
    }
}
```

### Find the REDIVIVA letter

```powershell
Update-HostStorageCache
Start-Sleep -Seconds 2
$volume = Get-Partition -DiskNumber $DiskNumber -ErrorAction SilentlyContinue |
    Get-Volume |
    Where-Object { $_.FileSystemLabel -eq "REDIVIVA" } |
    Select-Object -First 1
if ($null -eq $volume) {
    Say-Bad "No REDIVIVA volume on disk $DiskNumber. Do not continue."
} else {
    if (-not $volume.DriveLetter) {
        $part = Get-Partition -DiskNumber $DiskNumber |
            Where-Object { $_.Guid -eq $volume.UniqueId -or $_.AccessPaths -contains $volume.Path } |
            Select-Object -First 1
        if ($null -eq $part) {
            $part = Get-Partition -DiskNumber $DiskNumber |
                Where-Object { (Get-Volume -Partition $_).FileSystemLabel -eq "REDIVIVA" } |
                Select-Object -First 1
        }
        Add-PartitionAccessPath -DiskNumber $DiskNumber -PartitionNumber $part.PartitionNumber -AssignDriveLetter
        $volume = Get-Volume -Partition $part
    }
    if (-not $volume.DriveLetter) {
        Say-Bad "REDIVIVA has no drive letter. Do not continue."
    } else {
        $script:Letter = $volume.DriveLetter
        Say-Good "REDIVIVA is $($script:Letter):"
        Get-ChildItem -Name "$($script:Letter):\device_trees"
        Say-Next "Run the next block to copy $Dtb onto dtb.img."
    }
}
```

### Copy the panel device tree to dtb.img

```powershell
$src = "$($script:Letter):\device_trees\$Dtb"
$dst = "$($script:Letter):\dtb.img"
if (-not (Test-Path -LiteralPath $src)) {
    Say-Bad "No $src. Do not continue."
} else {
    Copy-Item -LiteralPath $src -Destination $dst -Force
    $a = (Get-FileHash -Algorithm SHA256 -LiteralPath $src).Hash
    $b = (Get-FileHash -Algorithm SHA256 -LiteralPath $dst).Hash
    if ($a -eq $b) {
        Say-Good "dtb.img matches $Dtb."
        if ($Memory -eq "DDR3") {
            Say-Next "Run the next block to write the DDR3 bootloader."
        } else {
            Say-Next "Memory is DDR4. Skip the DDR3 blocks and run the verify block."
        }
    } else {
        Say-Bad "dtb.img does not match $Dtb. Do not continue."
    }
}
```

### DDR3 only: write the bootloader

The file is read while the letter is online. The disk is then taken offline for the raw write, because that write has to be 666112 bytes: the 666105 file bytes, then the 7 bytes that were already in the last sector.

```powershell
if ($Memory -ne "DDR3") {
    Say-Next "Memory is not DDR3. Do not write a bootloader. Run the verify block."
} elseif (-not (Test-CardDisk)) {
    Say-Bad "Do not continue."
} else {
    $blPath = "$($script:Letter):\bootloader\H700_DDR3_u-boot-sunxi-with-spl.bin"
    $file = [System.IO.File]::ReadAllBytes($blPath)
    if ($file.Length -ne 666105) {
        Say-Bad "$blPath is $($file.Length) bytes, not 666105. Do not continue."
    } else {
        Set-Disk -Number $DiskNumber -IsOffline $true
        $drive = "\\.\PHYSICALDRIVE$DiskNumber"
        $disk = $null
        $ok = $false
        try {
            $disk = [System.IO.File]::Open($drive, 'Open', 'ReadWrite', 'ReadWrite')
            $disk.Position = 8192
            $sector = New-Object byte[] 666112
            $got = 0
            while ($got -lt 666112) {
                $n = $disk.Read($sector, $got, 666112 - $got)
                if ($n -le 0) { throw "Could not read the bootloader sector." }
                $got += $n
            }
            [Array]::Copy($file, 0, $sector, 0, 666105)
            $disk.Position = 8192
            $disk.Write($sector, 0, 666112)
            $disk.Flush()
            $ok = $true
        } catch {
            Say-Bad $_.Exception.Message
            Say-Bad "The bootloader was not written. Do not continue."
        } finally {
            if ($null -ne $disk) { $disk.Dispose() }
            Set-Disk -Number $DiskNumber -IsOffline $false
        }
        if ($ok) {
            Say-Good "Wrote the DDR3 bootloader at byte 8192 and kept the last 7 bytes of that sector."
            Say-Next "Run the next block to add the overlay line."
        }
    }
}
```

### DDR3 only: add the overlay line

The new line has two leading spaces and sits on the line after `FDT /dtb.img`.

```powershell
if ($Memory -ne "DDR3") {
    Say-Next "Memory is not DDR3. Leave extlinux.conf without the overlay line."
} else {
    $conf = "$($script:Letter):\extlinux\extlinux.conf"
    $text = [System.IO.File]::ReadAllText($conf)
    $newline = "`n"
    if ($text.Contains("`r`n")) { $newline = "`r`n" }
    $overlay = "  FDTOVERLAYS /overlays/sun50i-h700-anbernic-rg35xx-2024-ddr3.dtbo"
    $lines = New-Object System.Collections.Generic.List[string]
    foreach ($existing in ($text -replace "`r`n", "`n").Split("`n")) {
        if ($existing -notmatch 'sun50i-h700-anbernic-rg35xx-2024-ddr3\.dtbo') {
            [void]$lines.Add($existing)
        }
    }
    $fdt = -1
    for ($i = 0; $i -lt $lines.Count; $i++) {
        $trim = $lines[$i].TrimStart()
        if ($trim.Length -ge 3 -and $trim.Substring(0, 3).ToUpperInvariant() -eq "FDT") {
            $next = if ($trim.Length -eq 3) { "" } else { $trim.Substring(3, 1) }
            if ($next -eq "" -or $next -notmatch '[0-9A-Za-z]') { $fdt = $i; break }
        }
    }
    if ($fdt -lt 0) {
        Say-Bad "extlinux.conf has no FDT line. Do not continue."
    } else {
        $lines.Insert($fdt + 1, $overlay)
        [System.IO.File]::WriteAllText($conf, [string]::Join($newline, $lines.ToArray()))
        Say-Good "The overlay line is in extlinux.conf."
        Say-Next "Run the verify block."
    }
}
```

### Verify

The bootloader read is the one that is known to work on hardware: open `\\.\PHYSICALDRIVE<n>` for read, seek to 8192, read 666112 bytes, and hash the first 666105. This guide has not been run on hardware. The read is written that way so it matches that pattern.

```powershell
$fail = $false
if ($Memory -eq "DDR3") {
    $blPath = "$($script:Letter):\bootloader\H700_DDR3_u-boot-sunxi-with-spl.bin"
} else {
    $blPath = "$($script:Letter):\bootloader\H700_DDR4_u-boot-sunxi-with-spl.bin"
}
if (-not (Test-Path -LiteralPath $blPath)) {
    Say-Bad "Missing $blPath. Do not continue."
    $fail = $true
} else {
    $fileHash = (Get-FileHash -Algorithm SHA256 -LiteralPath $blPath).Hash.ToLowerInvariant()
    $drive = "\\.\PHYSICALDRIVE$DiskNumber"
    $disk = [System.IO.File]::Open($drive, 'Open', 'Read', 'ReadWrite')
    try {
        $disk.Position = 8192
        $raw = New-Object byte[] 666112
        $got = 0
        while ($got -lt 666112) {
            $n = $disk.Read($raw, $got, 666112 - $got)
            if ($n -le 0) { throw "Short read at the bootloader." }
            $got += $n
        }
        $sha = [System.Security.Cryptography.SHA256]::Create()
        $cardHash = [BitConverter]::ToString($sha.ComputeHash($raw, 0, 666105)).Replace('-', '').ToLowerInvariant()
        if ($cardHash -eq $fileHash) {
            Say-Good "The bootloader at byte 8192 matches $(Split-Path -Leaf $blPath)."
        } else {
            Say-Bad "The bootloader at byte 8192 does not match. Do not continue."
            $fail = $true
        }
    } catch {
        Say-Bad $_.Exception.Message
        Say-Bad "Do not continue."
        $fail = $true
    } finally {
        $disk.Dispose()
    }
}
$dtbSrc = "$($script:Letter):\device_trees\$Dtb"
$dtbDst = "$($script:Letter):\dtb.img"
if (-not (Test-Path -LiteralPath $dtbSrc) -or -not (Test-Path -LiteralPath $dtbDst)) {
    Say-Bad "dtb.img or the chosen device tree is missing. Do not continue."
    $fail = $true
} else {
    $a = (Get-FileHash -Algorithm SHA256 -LiteralPath $dtbSrc).Hash
    $b = (Get-FileHash -Algorithm SHA256 -LiteralPath $dtbDst).Hash
    if ($a -eq $b) {
        Say-Good "dtb.img matches $Dtb."
    } else {
        Say-Bad "dtb.img does not match $Dtb. Do not continue."
        $fail = $true
    }
}
Say-Next "extlinux.conf:"
Get-Content -LiteralPath "$($script:Letter):\extlinux\extlinux.conf"
$confText = Get-Content -LiteralPath "$($script:Letter):\extlinux\extlinux.conf" -Raw
$hasOverlay = $confText -match 'FDTOVERLAYS /overlays/sun50i-h700-anbernic-rg35xx-2024-ddr3\.dtbo'
if ($Memory -eq "DDR3") {
    if ($hasOverlay) { Say-Good "The DDR3 overlay line is present." }
    else { Say-Bad "The DDR3 overlay line is missing. Do not continue."; $fail = $true }
} else {
    if ($hasOverlay) { Say-Bad "A DDR4 card should not have the DDR3 overlay line. Do not continue."; $fail = $true }
    else { Say-Good "No DDR3 overlay line." }
}
if (-not $fail) {
    Say-Good "The checks passed."
    Say-Next "Eject the card, put it in the handheld, and hold the power button."
}
```

## Repair a card that already boots the wrong way

This is the "It didn't boot" tab, done by hand. It does not write the image again. Mount the `REDIVIVA` partition first (the mount block above, or the drive-letter block). Set `CARD` or `DiskNumber` to that same card and run the helper block if this is a new terminal.

The power light never comes on: the memory is wrong. Switch it and leave `dtb.img` alone.

- Card is DDR4 and should be DDR3: set `MEMORY=DDR3` (Linux) or `$Memory = "DDR3"` (PowerShell) and run the DDR3 bootloader block and the overlay block. Do not run the `dtb.img` copy.
- Card is DDR3 and should be DDR4: run the DDR4 bootloader block below, then the block that removes the overlay line. Do not run the `dtb.img` copy.

The light comes on but the screen is black or garbled, or the buttons do the wrong thing: only `dtb.img` is wrong. Set `DTB` or `$Dtb` from the table and run the copy block. Do not write a bootloader.

Moving the card to a different handheld: set the new panel and run the copy block. Set the memory too. DDR4 is the right guess when you are not sure. Not sure, in the app, keeps DDR4.

### Linux: write the DDR4 bootloader

```bash
if ! confirm_card; then
  true
else
  bl="$MNT/bootloader/H700_DDR4_u-boot-sunxi-with-spl.bin"
  len=$(wc -c < "$bl")
  if [ "$len" -ne 666105 ]; then
    bad "$bl is $len bytes, not 666105. Do not continue."
  else
    if sudo dd if="$bl" of="/dev/$CARD" bs=1K seek=8 conv=notrunc,fsync; then
      sync
      good "Wrote the DDR4 bootloader at byte 8192."
      next "Run the next block to remove the overlay line."
    else
      bad "The bootloader write failed. Do not continue."
    fi
  fi
fi
```

### Linux: remove the DDR3 overlay line

```bash
conf="$MNT/extlinux/extlinux.conf"
tmp=$(mktemp)
grep -v 'sun50i-h700-anbernic-rg35xx-2024-ddr3.dtbo' "$conf" > "$tmp"
cp -- "$tmp" "$conf"
rm -f "$tmp"
sync
if grep -q 'sun50i-h700-anbernic-rg35xx-2024-ddr3.dtbo' "$conf"; then
  bad "The overlay line is still there. Do not continue."
else
  good "The DDR3 overlay line is gone."
  next "Run the verify block with MEMORY=DDR4."
fi
```

### PowerShell: write the DDR4 bootloader

Same sector rule as the DDR3 write: 666112 bytes at offset 8192, and the last 7 bytes of that sector stay as they were.

```powershell
if (-not (Test-CardDisk)) {
    Say-Bad "Do not continue."
} else {
    $blPath = "$($script:Letter):\bootloader\H700_DDR4_u-boot-sunxi-with-spl.bin"
    $file = [System.IO.File]::ReadAllBytes($blPath)
    if ($file.Length -ne 666105) {
        Say-Bad "$blPath is $($file.Length) bytes, not 666105. Do not continue."
    } else {
        Set-Disk -Number $DiskNumber -IsOffline $true
        $drive = "\\.\PHYSICALDRIVE$DiskNumber"
        $disk = $null
        $ok = $false
        try {
            $disk = [System.IO.File]::Open($drive, 'Open', 'ReadWrite', 'ReadWrite')
            $disk.Position = 8192
            $sector = New-Object byte[] 666112
            $got = 0
            while ($got -lt 666112) {
                $n = $disk.Read($sector, $got, 666112 - $got)
                if ($n -le 0) { throw "Could not read the bootloader sector." }
                $got += $n
            }
            [Array]::Copy($file, 0, $sector, 0, 666105)
            $disk.Position = 8192
            $disk.Write($sector, 0, 666112)
            $disk.Flush()
            $ok = $true
        } catch {
            Say-Bad $_.Exception.Message
            Say-Bad "The bootloader was not written. Do not continue."
        } finally {
            if ($null -ne $disk) { $disk.Dispose() }
            Set-Disk -Number $DiskNumber -IsOffline $false
        }
        if ($ok) {
            Say-Good "Wrote the DDR4 bootloader at byte 8192 and kept the last 7 bytes of that sector."
            Say-Next "Run the next block to remove the overlay line."
        }
    }
}
```

### PowerShell: remove the DDR3 overlay line

```powershell
$conf = "$($script:Letter):\extlinux\extlinux.conf"
$text = [System.IO.File]::ReadAllText($conf)
$newline = "`n"
if ($text.Contains("`r`n")) { $newline = "`r`n" }
$kept = New-Object System.Collections.Generic.List[string]
foreach ($existing in ($text -replace "`r`n", "`n").Split("`n")) {
    if ($existing -notmatch 'sun50i-h700-anbernic-rg35xx-2024-ddr3\.dtbo') {
        [void]$kept.Add($existing)
    }
}
[System.IO.File]::WriteAllText($conf, [string]::Join($newline, $kept.ToArray()))
$after = [System.IO.File]::ReadAllText($conf)
if ($after -match 'sun50i-h700-anbernic-rg35xx-2024-ddr3\.dtbo') {
    Say-Bad "The overlay line is still there. Do not continue."
} else {
    Say-Good "The DDR3 overlay line is gone."
    Say-Next "Set Memory to DDR4 and run the verify block."
}
```

## Reference

| What | Value |
| --- | --- |
| Bootloader byte offset | 8192 |
| Bootloader file size | 666105 bytes |
| Bootloader size rounded to 512-byte sectors | 666112 bytes (1301 sectors) |
| Bytes of the last sector left unchanged | 7 |
| FAT boot partition | sector 32768, byte 16777216 |
| FAT label | `REDIVIVA` |
| DDR4 bootloader file | `bootloader/H700_DDR4_u-boot-sunxi-with-spl.bin` |
| DDR3 bootloader file | `bootloader/H700_DDR3_u-boot-sunxi-with-spl.bin` |
| Boot entry | `extlinux/extlinux.conf` |
| Device trees | `device_trees/` |
| File U-Boot loads | `dtb.img` |
| DDR3 overlay line | `  FDTOVERLAYS /overlays/sun50i-h700-anbernic-rg35xx-2024-ddr3.dtbo` |

The overlay line in that table starts with two spaces. It is inserted on the line immediately after `FDT /dtb.img`. The image ships with the DDR4 bootloader at byte 8192 and without that line.

| Handheld | Panel | `device_trees/` file |
| --- | --- | --- |
| RG35XX Pro | Original | `sun50i-h700-anbernic-rg35xx-pro.dtb` |
| RG40XX V | Original | `sun50i-h700-anbernic-rg40xx-v.dtb` |
| RG40XX V | v2 | `sun50i-h700-anbernic-rg40xx-v-v2-panel.dtb` |
| RG40XX H | Original | `sun50i-h700-anbernic-rg40xx-h.dtb` |
| RG40XX H | v2 | `sun50i-h700-anbernic-rg40xx-h-v2-panel.dtb` |
| RG35XX SP | Original | `sun50i-h700-anbernic-rg35xx-sp.dtb` |
| RG35XX SP | v2 | `sun50i-h700-anbernic-rg35xx-sp-v2-panel.dtb` |
| RG28XX | Original | `sun50i-h700-anbernic-rg28xx.dtb` |
| RG35XX (2024) | Original | `sun50i-h700-anbernic-rg35xx-2024.dtb` |
| RG35XX (2024) | Rev6 | `sun50i-h700-anbernic-rg35xx-2024-rev6-panel.dtb` |
| RG35XX H | Original | `sun50i-h700-anbernic-rg35xx-h.dtb` |
| RG35XX H | Rev6 | `sun50i-h700-anbernic-rg35xx-h-rev6-panel.dtb` |
| RG35XX Plus | Original | `sun50i-h700-anbernic-rg35xx-plus.dtb` |
| RG35XX Plus | Rev6 | `sun50i-h700-anbernic-rg35xx-plus-rev6-panel.dtb` |

RG35XX Pro and RG28XX have one panel. The other models have two. These pairs share a board, and nothing on the card tells them apart: RG35XX Pro and RG35XX H, RG40XX V and RG40XX H, RG28XX and RG35XX Plus. Use the name on the case.
