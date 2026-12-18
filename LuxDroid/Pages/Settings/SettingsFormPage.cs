// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Localization;
using LuxDroid.Localization;
using LuxDroid.Settings;
using System.Globalization;
using LuxDroid.Design;

namespace LuxDroid.Pages.Settings;

/// <summary>
/// A page of the settings: its fields in a column, and after the last one the button that saves them. Fields not
/// valid show their error, and the message about them stands before the button. A saved page closes with the Snackbar
/// «Settings saved»; in the first run the button is «Continue» and the page goes on to the next one instead.
/// </summary>
public abstract class SettingsFormPage : AppPage
{
    #region Class fields

    /// <summary>
    /// The fields of the page, in order, then the button
    /// </summary>
    private readonly FormColumn _fields = new FormColumn();

    /// <summary>
    /// The button, with the message about the fields not valid
    /// </summary>
    private readonly SubmitRow _submit;

    /// <summary>
    /// In the first run, where «Continue» goes; null for a page of the settings
    /// </summary>
    private readonly Func<Task>? _next;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the page
    /// </summary>
    /// <param name="texts">The texts of the app</param>
    /// <param name="settings">The settings</param>
    /// <param name="title">The title</param>
    /// <param name="next">In the first run, where «Continue» goes; null for a page of the settings</param>
    /// <param name="back">The page has a way back: false only for the first page of the first run</param>
    protected SettingsFormPage(IStringLocalizer<AppTexts> texts, AppSettingsStore settings, string title, Func<Task>? next, bool back = true)
        : base(title, back)
    {
        this.Texts = texts;
        this.Settings = settings;
        this._next = next;
        Button button = new Button(next is null ? texts["common.save"] : texts["common.continue"]);
        button.Clicked += async (_, _) => await this.SubmitAsync();
        this._submit = new SubmitRow(button);
        this._fields.Add(this._submit);
        ScrollView scroll = new ScrollView { Content = this._fields };
        this.Contents.Follow(scroll);
        this.Body = scroll;
    }

    #endregion

    #region Protected methods

    /// <summary>
    /// Checks the fields, showing their errors, and saves them when they are valid
    /// </summary>
    /// <returns>Whether the settings were saved</returns>
    protected abstract bool Collect();

    /// <summary>
    /// Adds <paramref name="fields"/> after the fields of the page, in order
    /// </summary>
    /// <param name="fields">The fields</param>
    protected void AddFields(params View[] fields)
    {
        foreach (View field in fields)
            this._fields.Insert(this._fields.Count - 1, field);
    }

    /// <summary>
    /// The choices of <paramref name="values"/>, each labelled with the text of its key after
    /// <paramref name="prefix"/>
    /// </summary>
    /// <typeparam name="TValue">The type of the values</typeparam>
    /// <param name="values">The values, in order</param>
    /// <param name="prefix">The start of the keys of the labels</param>
    /// <returns>The choices</returns>
    protected List<Choice<TValue>> Choices<TValue>(IEnumerable<TValue> values, string prefix)
    {
        List<Choice<TValue>> choices = new List<Choice<TValue>>();
        foreach (TValue value in values)
            choices.Add(new Choice<TValue>(value, this.Texts[prefix + value]));
        return choices;
    }

    /// <summary>
    /// A required text
    /// </summary>
    /// <param name="field">The field</param>
    /// <returns>The text; null when the field is empty</returns>
    protected string? Required(TextField field)
    {
        field.Error = string.IsNullOrEmpty(field.Text) ? this.Texts["errors.required"].Value : null;
        return field.Error is null ? field.Text : null;
    }

    /// <summary>
    /// A whole number from <paramref name="minimum"/> to <paramref name="maximum"/>
    /// </summary>
    /// <param name="field">The field</param>
    /// <param name="minimum">The lowest number</param>
    /// <param name="maximum">The highest number</param>
    /// <param name="outsideKey">The key of the error of a number outside the range</param>
    /// <returns>The number; null when the field is not valid</returns>
    protected int? Integer(TextField field, int minimum, int maximum, string outsideKey)
    {
        bool valid = int.TryParse(field.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out int value);

        if (string.IsNullOrEmpty(field.Text))
        {
            field.Error = this.Texts["errors.required"].Value;
        }
        else if (!valid)
        {
            field.Error = this.Texts["errors.number"].Value;
        }
        else if (value < minimum || value > maximum)
        {
            field.Error = this.Texts[outsideKey].Value;
        }
        else
        {
            field.Error = null;
        }

        return field.Error is null ? value : null;
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Saves the fields when they are valid, then closes the page or goes on to the next one of the first run
    /// </summary>
    private async Task SubmitAsync()
    {
        if (!this.Collect())
        {
            this._submit.Message = this.Texts["common.invalid"];
            return;
        }
        this._submit.Message = null;

        if (this._next is not null)
        {
            await this._next();
            return;
        }

        Snackbar.Show(this.Texts["common.saved"]);
        await this.CloseAsync();
    }

    #endregion

    #region Properties

    /// <summary>
    /// The texts of the app
    /// </summary>
    protected IStringLocalizer<AppTexts> Texts { get; }

    /// <summary>
    /// The settings
    /// </summary>
    protected AppSettingsStore Settings { get; }

    #endregion
}
