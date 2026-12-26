// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

namespace LuxDroid.Localization;

/// <summary>
/// The texts of the app, in <c>AppTexts.resx</c> (English) and <c>AppTexts.it.resx</c> (Italian): read them with
/// <c>IStringLocalizer&lt;AppTexts&gt;</c>, which also gives the ones the applications share, of
/// <see cref="LuxHPA.Api.Presentation.PresentationTexts"/>. A key is the dotted path of the text, as
/// <c>settings.output</c>; a text with values takes them as composite format items, <c>{0}</c> first. The language is
/// the one of the phone, English when the app does not have it.
/// </summary>
public sealed class AppTexts;
