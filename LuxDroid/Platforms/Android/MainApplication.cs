// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Android.App;
using Android.Runtime;

namespace LuxDroid;

/// <summary>
/// The Android application, which builds the MAUI app of <see cref="MauiProgram"/>
/// </summary>
[Application]
public sealed class MainApplication : MauiApplication
{
    #region Constructor

    /// <summary>
    /// Creates the application on its Java instance
    /// </summary>
    /// <param name="handle">The Java instance</param>
    /// <param name="ownership">Who owns the reference to it</param>
    public MainApplication(IntPtr handle, JniHandleOwnership ownership) : base(handle, ownership)
    {
    }

    #endregion

    #region Protected methods

    /// <inheritdoc />
    protected override MauiApp CreateMauiApp()
    {
        return MauiProgram.CreateMauiApp();
    }

    #endregion
}
