# Android build troubleshooting

## `APT2098` + `APT2261` on `microsoft_maui_essentials_fileprovider_file_paths.xml`

```
error APT2098: xml_microsoft_maui_essentials_fileprovider_file_paths.xml.flat:
  error: failed to open file.
error APT2261: ...\obj\Debug\net11.0-android\lp\180\jl\res\xml\
  microsoft_maui_essentials_fileprovider_file_paths.xml : file failed to compile.
```

This pair is **not a code error**. `aapt2` compiles every Android resource in an
intermediate folder (`obj\Debug\net11.0-android\lp\<n>\jl\res\...`) into a `.flat`
file, then links them. Here the compile step (`APT2261`) could not write the
`.flat`, so the link step (`APT2098`) could not read it. The resource itself comes
from the MAUI Essentials package inside the installed SDK pack — it is not part of
this repository and nothing in `Pages/`, `Controls/` or the `.csproj` can corrupt
it.

Something is stopping aapt2 from creating files in `obj`. In practice it is one
of these, and they stack:

| Cause | Symptom |
| --- | --- |
| Project living in `Downloads` / `Documents` / `Desktop` with **Defender Controlled Folder Access** on | first file-write of the build fails; other folders build fine |
| **Stale `obj`/`bin`** after the folder was moved or copied | same file every time, `dotnet clean` alone does not help |
| **Nested duplicate copy** of the repo (`MobileApp\FishGo\CSharp-Mobile-Development\MobileApp`) | doubles the path length and makes MSBuild glob duplicate `*.cs` / `*.xaml` |
| Path length close to `MAX_PATH` (260) | `obj\...\lp\180\jl\res\xml\...xml.flat` overflows once aapt2 adds its temp prefix |

### Fix (in this order)

```powershell
# 0. release handles held by a previous build
dotnet build-server shutdown

# 1. build from a SHORT path outside the user profile's protected folders
#    e.g. C:\dev\FishGo  (git clone, or copy the extracted folder there)
cd C:\dev\FishGo\CSharp-Mobile-Development\MobileApp
Get-ChildItem          # must show MobileApp.csproj and NO nested "FishGo" folder

# 2. if a nested copy exists, delete it — it is a duplicate of the whole repo
Remove-Item -Recurse -Force .\FishGo

# 3. wipe intermediates in the copy you are about to build
Remove-Item -Recurse -Force .\obj, .\bin -ErrorAction SilentlyContinue
Get-ChildItem -Recurse -File | Unblock-File     # clear "downloaded" flags

# 4. build
dotnet restore
dotnet build -t:Run -f net11.0-android
```

If it still fails at the same file, the build folder is being blocked or the path
is still too deep:

```powershell
# administrator PowerShell
Get-MpPreference | Select-Object EnableControlledFolderAccess
Add-MpPreference -ExclusionPath "C:\dev\FishGo"

# allow paths longer than 260 characters
Set-ItemProperty 'HKLM:\SYSTEM\CurrentControlSet\Control\FileSystem' -Name LongPathsEnabled -Value 1
```

As a last resort, push the intermediates somewhere shallow:

```powershell
dotnet build -t:Run -f net11.0-android -p:BaseIntermediateOutputPath=C:\gfobj\MobileApp\
```

### Also worth knowing

- `dotnet build -t:Run` reports `MSB3073 … exited with code 9009` in well under a
  second when the Android apphost is missing; that is a tooling problem, not a
  compile error — re-run without `-t:Run`.
- The emulator must be reachable on the API port after every reboot:
  `adb reverse tcp:5120 tcp:5120`.

## App shows "Cannot reach the FishGo server"

The API is usually fine when this appears — the app talks to `127.0.0.1:5120`
*inside the emulator*, and that loopback only exists after `adb reverse`:

```powershell
adb devices                     # emulator-5554   device
adb reverse --list              # expect tcp:5120 tcp:5120
adb reverse tcp:5120 tcp:5120   # add it back after an emulator reboot
```

`adb reverse` is per emulator session: restarting the emulator (or a new AVD)
drops it, while rebuilding the app keeps it. Verify the host side first:

```powershell
Invoke-RestMethod http://localhost:5120/health
```

If the tunnel is in place and the app still cannot connect, point the app at the
emulator's host alias instead of loopback — `10.0.2.2:5120` in
`BuyerSession.Api` / the seller pages' `HttpClient` — and rebuild.
- `INSTALL_FAILED_*` on redeploy: `adb uninstall com.companyname.mobileapp`.

## API hangs ~30 s, then the app says "The server took too long to respond"

```
System.TimeoutException: A timeout occurred after 30000ms selecting a server ...
MongoDB.Driver.MongoConnectionException:
  Connection refused ... 'localhost:27017'
```

**MongoDB is not running.** The API process itself is healthy — it listens, then
fails the moment a request touches the database, because the driver connects
lazily. Nothing is wrong with the app.

Start it, depending on how it was installed:

```powershell
Get-Service *mongo*                      # is there a service?
Start-Service MongoDB                    # installed as a Windows service

where.exe mongod                         # installed as a binary?
mongod --dbpath C:\data\db               # run it in its own terminal

docker run -d --name fishgo-mongo -p 27017:27017 mongo:7   # docker
```

Confirm from the host before touching the app:

```powershell
Invoke-RestMethod http://localhost:5120/health
```

`Healthy` means the API can reach Mongo. A MongoDB Atlas cluster works too — point
`MongoDB__ConnectionString` at it before `dotnet run`.

Since this failure cost 30 seconds of confusing timeout, the API now:

- uses a **5 second** server-selection timeout, so it fails fast instead of
  looking hung;
- logs `MongoDB reachable at ...` or a loud `MongoDB is NOT reachable at ...`
  banner right after startup;
- answers database-down requests with **503** and a readable JSON `message`
  (which the app displays) instead of a bare 500.

## Hundreds of CS0102 / CS0111 / CS0229 errors, plus "Duplicate 'Activity' attribute"

```
error CS0102: The type 'SellerOrderPage' already contains a definition for 'currentFilter'
error CS0111: Type 'SellerOrderPage' already defines a member called 'LoadOrdersAsync'
error CS0229: Ambiguity between 'SellerOrderPage.BottomNavigationHost' and '...BottomNavigationHost'
error CS0579: Duplicate 'Activity' attribute
```

**The same source files are being compiled twice.** Nothing is wrong with the code —
MSBuild's default globs (`**/*.cs`, `**/*.xaml`) include everything under the project
folder, so if a second copy of the repository sits *inside* the project tree, every
class is declared twice and the compiler reports it once per member.

The generated file names give the tell. One set of XAML source-gen files is named

```
Pages_Seller_SellerOrderPage.xaml.sg.cs                    <- the real file
```

and another

```
FishGo_CSharp-Mobile-Development_MobileApp_Pages_Seller_... <- a nested FishGo\... copy
```

The prefix is the relative path with separators replaced, so that second file lives at
`FishGo\CSharp-Mobile-Development\MobileApp\Pages\Seller\SellerOrderPage.xaml` — inside
the project.

Find it:

```powershell
Get-ChildItem -Recurse -Filter SellerOrderPage.xaml | Select-Object FullName
Get-ChildItem -Recurse -Filter MainActivity.cs       | Select-Object FullName
```

More than one hit per file confirms a nested extract (e.g. a zip unpacked into the
folder that already contained the repo). Delete the extra copy, then:

```powershell
Remove-Item -Recurse -Force obj, bin
dotnet build -t:Run -f net11.0-android
```

Also check that the shell is in the intended clone — the build must run from
`C:\dev\FishGo\CSharp-Mobile-Development\MobileApp`, not from an archive in
`Downloads`. Only one clone should be built at a time; an old copy in `Downloads`
is useful for nothing but this class of confusion.

## Atlas: "MongoDB is NOT reachable at mongodb+srv://…"

A `mongodb+srv` cluster is far slower to reach than a local `mongod`: the driver
does a DNS SRV lookup, a TLS handshake and authentication on the first connection.
The API therefore uses **20 s** for `mongodb+srv` connections and **5 s** for local
ones, overridable with:

```powershell
$env:MongoDB__ServerSelectionTimeoutSeconds='30'
```

Before blaming the app, prove the string and the network with a client that waits
longer than the API does:

```powershell
mongosh "mongodb+srv://user:password@cluster.xxxxx.mongodb.net/" --eval "db.runCommand({ping:1})"
```

| Result | Meaning |
| --- | --- |
| `{ ok: 1 }` | string is fine — if the API still fails, raise the timeout above |
| `Authentication failed` | wrong database user or password (URL-encode `$ & @ : / ? #`) |
| `Server selection timed out` / `connection timed out` | Atlas → **Network Access** has not allowed this IP; free clusters also **pause** after inactivity — resume it |
| `connection string is not valid` | a literal `<` `>` left in, or an underscore in the host (DNS forbids `_`) |

`MongoDB__DatabaseName` decides *which* database inside the cluster is used. The
app defaults to `MobileAppDB`; set it to `FishGo` to write into a database you
created by hand. Data Explorer showing an empty database usually means the API is
writing to the other one — check `$env:MongoDB__DatabaseName` in the window that is
actually running the API.

## Emulator frozen: boot splash, or `Can't find service: package`

```
error XA0010: Performing Incremental Install
  adb.exe: failed to install … cmd: Can't find service: package
```

`Can't find service: package` does not mean the APK is bad. It means Android's
`system_server` is not running inside the emulator, so there is no package manager
to install into. The window usually shows the four coloured dots of the boot splash,
and `getprop sys.boot_completed` may even print `1` — a leftover from the partial
boot. The framework died after the system property was set.

Confirm the diagnosis before changing the app:

```powershell
adb shell service check package     # "Service package: not found"  => dead framework
adb shell getprop sys.boot_completed
```

### Recovery

```powershell
# 1. Stop everything that holds the device
adb kill-server
Get-Process qemu-system-x86_64, emulator -ErrorAction SilentlyContinue | Stop-Process -Force

# 2. Clear stale AVD locks (they survive a crash and block the next boot)
Remove-Item "$env:USERPROFILE\.android\avd\YOUR_AVD_NAME.avd\*.lock" -Recurse -Force -ErrorAction SilentlyContinue

# 3. Cold boot — no snapshot, so nothing broken is restored
$emu = "$env:LOCALAPPDATA\Android\Sdk\emulator\emulator.exe"
adb start-server
& $emu -avd YOUR_AVD_NAME -gpu host -no-snapshot-load
```

Wait for the launcher, not for the window:

```powershell
adb wait-for-device
adb shell service check package        # "Service package: found"
adb shell getprop sys.boot_completed   # 1
adb shell dumpsys window | Select-String mCurrentFocus   # a launcher, not the splash
```

Then `adb reverse tcp:5120 tcp:5120` and build again. If the same freeze returns on
the next boot, add `-wipe-data` once; if it still returns, the system image itself is
the problem — recreate the AVD (see below).

### Why API 37 images do this

Preview system images (`android-37`) ship immature `system_server` builds that
crash-loop on some hosts. The app targets `SupportedOSPlatformVersion` 24.0, so any
image from API 24 up runs it. Prefer a stable image — API 35 or 36 — for day-to-day
work:

```powershell
$sdk = "$env:LOCALAPPDATA\Android\Sdk"
& "$sdk\cmdline-tools\latest\bin\sdkmanager.bat" "system-images;android-35;google_apis_playstore;x86_64"
& "$sdk\cmdline-tools\latest\bin\avdmanager.bat" create avd -n FishGo_API35 `
    -k "system-images;android-35;google_apis_playstore;x86_64" -d pixel_6
& "$sdk\emulator\emulator.exe" -avd FishGo_API35 -gpu host
```

Or use Device Manager in Visual Studio: **Add a device → Pixel 6 → API 35**.
