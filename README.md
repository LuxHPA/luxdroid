# LuxDroid

The Android app of [Lux High Precision Audio](https://luxhpa.github.io): a LuxDSP player and a remote control for your
music server. It plays through a USB DAC with its own USB driver, through the built-in DAC or through any other Android
audio output, and includes the LuxDSP admin pages.

For downloads and the user guide, see [luxhpa.github.io](https://luxhpa.github.io).

## Build

The app is built with the sources of `luxoutput`, `luxplayer`, `luxapi`, `luxprotocol` and `luxdesign`, the design
system. The projects reference them by relative path, so clone the six repositories side by side. The build requires the
.NET 10 SDK with the `maui-android` workload, a JDK, the Android SDK and NDK, Rust installed with rustup and the
`aarch64-linux-android` target, and cargo-ndk.

Set the paths of your toolchains in `Directory.Build.local.props`, which git ignores: `JavaSdkDirectory`,
`AndroidSdkDirectory`, `AndroidNdkDirectory` and `LuxRustToolchainDirectory`, the `bin` folder of the Rust toolchain.

```sh
for repo in luxdroid luxoutput luxplayer luxapi luxprotocol luxdesign; do git clone https://github.com/LuxHPA/$repo.git; done
dotnet test luxdroid/LuxDroid.Tests
dotnet publish luxdroid/LuxDroid/LuxDroid.csproj -c Release -f net10.0-android
```

## License

GPL-3.0-or-later, see [LICENSE](LICENSE). The app includes the Geist fonts (SIL Open Font License 1.1) and the Lucide
icons (ISC License) from `luxdesign`. Their licenses are in the APK assets.
