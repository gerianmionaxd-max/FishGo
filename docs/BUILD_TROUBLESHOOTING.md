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
- `INSTALL_FAILED_*` on redeploy: `adb uninstall com.companyname.mobileapp`.
