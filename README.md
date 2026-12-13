# LuxDroid

The Android app of [LuxHPA](https://luxhpa.github.io): a LuxDSP player on the phone, which plays
on a USB DAC through its own USB driver, on the built-in DAC or wherever Android plays media, and a
remote control of the music server through LuxDSP, with the administration of LuxDSP inside the app.

To download, install and use LuxDroid, see the app guide on
[luxhpa.github.io](https://luxhpa.github.io).

## Build

The app builds from the sources of `luxoutput`, `luxplayer`, `luxapi` and `luxprotocol`, which the
projects reference by relative path, so the five repositories are cloned side by side. The build
needs the .NET 10 SDK with the `maui-android` workload, a JDK, the Android SDK and NDK, Rust through
rustup with the `aarch64-linux-android` target, cargo-ndk, and the extracted sources of the
[libopus 1.6.1 release](https://downloads.xiph.org/releases/opus/opus-1.6.1.tar.gz), which the
output library decodes Opus with.

`Directory.Build.local.props`, ignored by git, names the toolchains of the machine:
`JavaSdkDirectory`, `AndroidSdkDirectory`, `AndroidNdkDirectory`, `LuxRustToolchainDirectory`,
the `bin` folder of the Rust toolchain, and `LuxOpusSourceDirectory`, the folder of the libopus
sources.

```sh
for repo in luxdroid luxoutput luxplayer luxapi luxprotocol; do git clone https://github.com/LuxHPA/$repo.git; done
dotnet test luxdroid/LuxDroid.Tests
dotnet publish luxdroid/LuxDroid/LuxDroid.csproj -c Release -f net10.0-android
```

## License

GPL-3.0-or-later, see [LICENSE](LICENSE).
