// SPDX-FileCopyrightText: 2026 Simone Filippini <info@simonefilippini.it>
// SPDX-License-Identifier: GPL-3.0-or-later

using Microsoft.Extensions.Localization;
using LuxDroid.Design;
using LuxDroid.Localization;
using LuxDroid.Server;
using LuxHPA.Api;
using LuxHPA.Api.Json;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace LuxDroid.Pages.Player;

/// <summary>
/// The steps of the current track of the player the app controls, the chain of SoX under one band, and the clipping of
/// the whole path. The phone shows its device in a step of its own, which ends the path, in place of the device step
/// of LuxDSP; another player ends the path with the device step. While the phone plays on a driver of Android the
/// music volume of Android attenuates, and the step of the phone shows it in place of the volume step of LuxDSP.
/// </summary>
/// <param name="Clipping">A step clips</param>
/// <param name="Route">The format at the source and at the player; null without a source or a transport step</param>
/// <param name="Items">The rows of the path</param>
public sealed record SignalPathView(bool Clipping, SignalRoute? Route, IReadOnlyList<SignalPathRow> Items)
{
    #region Public methods

    /// <summary>
    /// The view of a path with the live values of its stream
    /// </summary>
    /// <param name="texts">The texts of the interface</param>
    /// <param name="formats">The labels of numbers and rates</param>
    /// <param name="path">The path</param>
    /// <param name="phone">The path is the one of the phone, whose own step takes the place of the device step</param>
    /// <param name="androidVolume">The phone plays on a driver of Android, whose music volume attenuates</param>
    /// <returns>The view</returns>
    public static SignalPathView Of(IStringLocalizer<AppTexts> texts, Formats formats, SignalPathPresence path, bool phone, bool androidVolume)
    {
        return new Builder(texts, formats).Build(path, phone, androidVolume);
    }

    #endregion

    #region Nested classes

    /// <summary>
    /// Describes the steps in the language in use
    /// </summary>
    private sealed class Builder
    {
        #region Constants

        /// <summary>
        /// The text of a missing value
        /// </summary>
        private const string MISSING = "—";

        #endregion

        #region Class fields

        /// <summary>
        /// The texts of the interface
        /// </summary>
        private readonly IStringLocalizer<AppTexts> _texts;

        /// <summary>
        /// The labels of numbers and rates
        /// </summary>
        private readonly Formats _formats;

        #endregion

        #region Constructor

        /// <summary>
        /// Creates the builder
        /// </summary>
        /// <param name="texts">The texts of the interface</param>
        /// <param name="formats">The labels of numbers and rates</param>
        public Builder(IStringLocalizer<AppTexts> texts, Formats formats)
        {
            this._texts = texts;
            this._formats = formats;
        }

        #endregion

        #region Public methods

        /// <summary>
        /// The view of a path with the live values of its stream
        /// </summary>
        /// <param name="path">The path</param>
        /// <param name="phone">The path is the one of the phone, whose own step takes the place of the device step</param>
        /// <param name="androidVolume">The phone plays on a driver of Android, whose music volume attenuates</param>
        /// <returns>The view</returns>
        public SignalPathView Build(SignalPathPresence path, bool phone, bool androidVolume)
        {
            List<SignalPathRow?> rows = this.Rows(path, phone, androidVolume);
            List<SignalPathRow> items = this.Items(path, rows);
            SignalRoute? route = this.Route(path);

            return new SignalPathView(Clipping(path.Live), route, items);
        }

        #endregion

        #region Private methods

        /// <summary>
        /// A row for each step, by its index; none for the device of the phone, nor for the volume under the music
        /// volume of Android
        /// </summary>
        /// <param name="path">The path</param>
        /// <param name="phone">The path is the one of the phone, whose own step takes the place of the device step</param>
        /// <param name="androidVolume">The phone plays on a driver of Android, whose music volume attenuates</param>
        /// <returns>The row of each step; null for a step without one</returns>
        private List<SignalPathRow?> Rows(SignalPathPresence path, bool phone, bool androidVolume)
        {
            List<SignalPathRow?> rows = new List<SignalPathRow?>(path.Steps.Count);

            for (int index = 0; index < path.Steps.Count; index++)
            {
                SignalStep step = path.Steps[index];
                if ((phone && step.Kind == StepKind.Device) || (androidVolume && step.Kind == StepKind.Volume))
                {
                    rows.Add(null);
                }
                else
                {
                    rows.Add(this.Row(path, index, path.Live));
                }
            }
            return rows;
        }

        /// <summary>
        /// The rows of the path in order: the steps before the chain, all of them without a chain; the heading of the
        /// chain with the steps it runs; the steps after the chain
        /// </summary>
        /// <param name="path">The path</param>
        /// <param name="rows">The row of each step; null for a step without one</param>
        /// <returns>The rows</returns>
        private List<SignalPathRow> Items(SignalPathPresence path, List<SignalPathRow?> rows)
        {
            List<SignalPathRow> items = new List<SignalPathRow>();
            int start = path.Chain.Start;
            int end = path.Chain.End;
            int head = end > start ? Math.Min(start, rows.Count) : rows.Count;

            for (int index = 0; index < head; index++)
            {
                if (rows[index] is not null)
                    items.Add(rows[index]!);
            }
            if (end > start)
            {
                items.Add(this.ChainHeading(path, rows));
                for (int index = end; index < rows.Count; index++)
                {
                    if (rows[index] is not null)
                        items.Add(rows[index]!);
                }
            }
            return items;
        }

        /// <summary>
        /// The heading of the chain of SoX, with its engine, its state and speed, and the steps it runs
        /// </summary>
        /// <param name="path">The path, with a chain</param>
        /// <param name="rows">The row of each step; null for a step without one</param>
        /// <returns>The heading</returns>
        private SignalPathRow ChainHeading(SignalPathPresence path, List<SignalPathRow?> rows)
        {
            SignalLive? live = path.Live;
            int end = path.Chain.End;
            EngineBackend.Vulkan? vulkan = path.Engine as EngineBackend.Vulkan;
            List<SignalPathChip> chips = new List<SignalPathChip>();
            List<string> title = new List<string> { this._texts["signalPath.sox"], vulkan is null ? this._texts["signalPath.cpu"] : this._texts["signalPath.vulkan"] };
            List<SignalPathFact> details = new List<SignalPathFact>();
            List<SignalPathRow> steps = new List<SignalPathRow>();

            if (live?.Chain is not null)
            {
                ChainLive chain = live.Chain;
                chips.Add(new SignalPathChip(chain.Running ? this._texts["signalPath.running"] : this._texts["signalPath.finished"], Pulse: chain.Running));
                if (chain.Speed is not null)
                    chips.Add(new SignalPathChip(this._texts["signalPath.speed", this._formats.Number(chain.Speed.Value, chain.Speed.Value < 10 ? 1 : 0)]));
            }
            if (vulkan is not null)
            {
                string profile = SnakeCaseEnumConverter<VulkanProfile>.Name(vulkan.Profile);
                LocalizedString known = this._texts["settings.vulkanProfiles." + profile];
                title.Add(known.ResourceNotFound ? profile : known.Value);
            }
            if (path.Latency is not null)
            {
                LatencyPresence latency = path.Latency;
                details.Add(new SignalPathFact(this._texts["signalPath.latency"], this._texts["signalPath.latencyValue", this._formats.Number(latency.Milliseconds, 1), this._formats.Number(latency.Samples), this._formats.Rate(latency.RateHz)]));
            }
            for (int index = path.Chain.Start; index < end; index++)
            {
                if (rows[index] is not null)
                    steps.Add(rows[index]!);
            }

            return new SignalPathRow(
                SignalPathRow.CHAIN_KEY,
                string.Join(" · ", title),
                string.Empty,
                chips,
                details,
                CommandLine.Posix(path.Steps[end - 1].Command),
                false,
                steps);
        }

        /// <summary>
        /// The format at the source and at the player, as «FLAC 96 kHz 24 bit → PCM 96 kHz 24 bit»
        /// </summary>
        /// <param name="path">The path</param>
        /// <returns>The route; null without a source or a transport step</returns>
        private SignalRoute? Route(SignalPathPresence path)
        {
            SignalStep? source = null;
            SignalStep? transport = null;
            List<string> from;
            List<string> to;

            foreach (SignalStep step in path.Steps)
            {
                if (source is null && step.Kind == StepKind.Source)
                    source = step;
                if (transport is null && step.Kind == StepKind.Transport)
                    transport = step;
            }
            if (source is null || transport is null)
                return null;

            from = this.FormatParts(source.Output, false);
            to = this.FormatParts(transport.Output, false);
            from.Insert(0, Text(source.Params["container"], string.Empty).ToUpperInvariant());
            to.Insert(0, Carried(transport.Output));
            return new SignalRoute(string.Join(' ', from), string.Join(' ', to));
        }

        /// <summary>
        /// Whether a step clips: an exact count above zero, or the running total of a chain that runs
        /// </summary>
        /// <param name="live">The measurements of the stream; null without</param>
        /// <returns>Whether the path clips</returns>
        private static bool Clipping(SignalLive? live)
        {
            bool clipping = false;

            if (live is not null)
            {
                foreach (StepClip clip in live.Clips)
                {
                    if (clip.Samples > 0)
                        clipping = true;
                }
                if (live.Chain is not null && live.Chain.Running && live.Chain.Clipped > 0)
                    clipping = true;
            }
            return clipping;
        }

        /// <summary>
        /// The row of a step, with its live values
        /// </summary>
        /// <param name="path">The path</param>
        /// <param name="index">The index of the step in the path</param>
        /// <param name="live">The measurements of the stream; null without</param>
        /// <returns>The row</returns>
        private SignalPathRow Row(SignalPathPresence path, int index, SignalLive? live)
        {
            SignalStep step = path.Steps[index];
            StepFace face = this.Describe(path, index);
            List<SignalPathChip> chips = new List<SignalPathChip>();
            string code;

            if (live is not null)
            {
                if (step.Kind == StepKind.Source)
                    face.Details.Add(new SignalPathFact(this._texts["signalPath.buffer"], this._texts["signalPath.held", $"{this._formats.Number(live.Front.HeldMs / 1000, 1)} s", $"{this._formats.Number(live.Front.CapacityMs / 1000, 1)} s"]));
                chips = this.LiveChips(step, index, live);
            }

            code = step.Kind == StepKind.Decode ? CommandLine.Posix(step.Command) : string.Empty;
            return new SignalPathRow(index.ToString(CultureInfo.InvariantCulture), face.Title, face.Fact, chips, face.Details, code, chips.Exists(chip => chip.Danger), Array.Empty<SignalPathRow>());
        }

        /// <summary>
        /// The name, the one-line fact and the parameters of a step, by its kind
        /// </summary>
        /// <param name="path">The path</param>
        /// <param name="index">The index of the step in the path</param>
        /// <returns>The description of the step</returns>
        private StepFace Describe(SignalPathPresence path, int index)
        {
            SignalStep step = path.Steps[index];
            JsonObject p = step.Params;

            switch (step.Kind)
            {
                case StepKind.Source:
                {
                    List<string> parts = this.FormatParts(step.Output, true);
                    parts.Insert(0, Text(p["container"]).ToUpperInvariant());
                    return new StepFace(
                        this._texts["signalPath.source"], string.Join(" · ", parts),
                        [new SignalPathFact(this._texts["signalPath.container"], Text(p["container"]))]);
                }
                case StepKind.Decode:
                    return new StepFace(this._texts["signalPath.decode"], string.Join(" · ", this.FormatParts(step.Output, false)), []);
                case StepKind.Resample:
                {
                    string from = index > 0 ? this._formats.Rate(RateOf(path.Steps[index - 1].Output)) : MISSING;
                    return new StepFace(
                        this._texts["signalPath.resample"], $"{from} → {this._formats.Rate((uint)(Number(p["rate_hz"]) ?? 0))}",
                        [
                            new SignalPathFact(this._texts["signalPath.quality"], this._formats.ResamplerQuality(Text(p["quality"]))),
                            new SignalPathFact(this._texts["signalPath.phase"], this._formats.ResamplerPhase(Text(p["phase"]))),
                        ]);
                }
                case StepKind.Headroom:
                {
                    string fact = p["automatic"]?.GetValueKind() == JsonValueKind.True
                        ? $"{this.SignedDb(Number(p["gain_db"]), 1)} · {this._texts["signalPath.auto"]}"
                        : this.SignedDb(Number(p["gain_db"]), 1);
                    return new StepFace(this._texts["signalPath.headroom"], fact, []);
                }
                case StepKind.Equalizer:
                    return this.Equalizer(p);
                case StepKind.Fir:
                    return this.Fir(p);
                case StepKind.Gain:
                    return new StepFace(
                        Named(p, this._texts["elements.names.gain"]), $"{this.SignedDb(Number(p["gain_db"]), 1)} · {this.Channels(p["channels"])}", []);
                case StepKind.Delay:
                    return new StepFace(
                        Named(p, this._texts["elements.names.delay"]), $"{this.NumberText(p["delay_ms"], 3)} ms · {this.Channels(p["channels"])}", []);
                case StepKind.Crossfeed:
                    return this.Crossfeed(p);
                case StepKind.Align:
                {
                    string fact = MISSING;
                    if (p["delays"] is JsonArray delays)
                    {
                        List<string> parts = new List<string>();
                        foreach (JsonNode? delay in delays)
                            parts.Add(Text(delay));
                        fact = string.Join(" · ", parts);
                    }
                    return new StepFace(this._texts["signalPath.align"], fact, []);
                }
                case StepKind.Pad:
                    return new StepFace(this._texts["signalPath.pad"], this._texts["signalPath.samples", this.NumberText(p["tail_samples"], 0)], []);
                case StepKind.Dither:
                    return this.Dither(p);
                case StepKind.Write:
                    return this.Write(step);
                case StepKind.Modulate:
                    return this.Modulate(step);
                case StepKind.Encode:
                {
                    List<string> parts = this.FormatParts(step.Output, false);
                    parts.Insert(0, "Opus");
                    parts.Add("VBR");
                    return new StepFace(
                        this._texts["signalPath.encode"],
                        string.Join(" · ", parts),
                        [new SignalPathFact(this._texts["signalPath.complexity"], Text(p["complexity"]))]);
                }
                case StepKind.Transport:
                {
                    List<string> parts = this.FormatParts(step.Output, false);
                    parts.Insert(0, Carried(step.Output));
                    return new StepFace(this._texts["signalPath.transport"], string.Join(" · ", parts), []);
                }
                case StepKind.Device:
                    return this.Device(p);
                case StepKind.Volume:
                    return this.Volume(p);
                default:
                    return new StepFace(SnakeCaseEnumConverter<StepKind>.Name(step.Kind), string.Join(" · ", this.FormatParts(step.Output, false)), []);
            }
        }

        /// <summary>
        /// The device of the player: its name or backend, its access, its sample format, its rate and its delay
        /// </summary>
        /// <param name="p">The parameters of the step</param>
        /// <returns>The description of the step</returns>
        private StepFace Device(JsonObject p)
        {
            JsonObject? format = p["format"] as JsonObject;
            string? backend = p["backend"] is null ? null : this._formats.Backend(p["backend"].Deserialize(ServerJsonContext.Default.OutputBackend)!);
            string name = Text(p["device"], string.Empty);
            string sample = Text(format?["sample"], string.Empty);
            double? hardwareRate = Number(format?["device_rate_hz"]);
            double? delay = Number(p["delay_us"]);
            List<SignalPathFact> details = new List<SignalPathFact>();
            string access = Text(p["access"], string.Empty) switch
            {
                "exclusive" => this._texts["signalPath.exclusive"],
                "shared" => this._texts["signalPath.shared"],
                _ => MISSING,
            };

            details.Add(new SignalPathFact(this._texts["signalPath.access"], access));
            if (sample.Length > 0)
                details.Add(new SignalPathFact(this._texts["signalPath.sampleFormat"], sample));
            if (hardwareRate > 0)
                details.Add(new SignalPathFact(this._texts["signalPath.hardwareRate"], this._formats.Rate((uint)hardwareRate.Value)));
            details.Add(new SignalPathFact(
                this._texts["signalPath.deviceDelay"], delay is null ? this._texts["signalPath.undeclared"] : $"{this._formats.Number(delay.Value / 1000, 1)} ms"));
            // The standard output has "-" for a device: only the backend names it
            return new StepFace(
                this._texts["signalPath.device"], string.Join(" · ", new[] { name == "-" ? null : name, backend }.Where(part => !string.IsNullOrEmpty(part))), details);
        }

        /// <summary>
        /// A band of the equalizer: its shape, frequency, Q, gain when it has one, and channels
        /// </summary>
        /// <param name="p">The parameters of the step</param>
        /// <returns>The description of the step</returns>
        private StepFace Equalizer(JsonObject p)
        {
            string shape = this.Labelled("elements.shapes.", p["shape"]);
            string frequency = $"{this.NumberText(p["frequency_hz"], 1)} Hz";
            string q = this.NumberText(p["q"], 3);
            List<string> parts = new List<string> { $"{shape} {frequency}", $"Q {q}" };
            List<SignalPathFact> details = new List<SignalPathFact>();

            details.Add(new SignalPathFact(this._texts["signalPath.shape"], shape));
            details.Add(new SignalPathFact(this._texts["signalPath.frequency"], frequency));
            details.Add(new SignalPathFact("Q", q));
            if (p.ContainsKey("gain_db"))
            {
                string gain = this.SignedDb(Number(p["gain_db"]), 1);
                parts.Add(gain);
                details.Add(new SignalPathFact(this._texts["signalPath.gain"], gain));
            }
            details.Add(new SignalPathFact(this._texts["signalPath.channels"], this.Channels(p["channels"])));
            return new StepFace(Named(p, this._texts["elements.names.eq"]), string.Join(" · ", parts), details);
        }

        /// <summary>
        /// A FIR filter: its impulse, the variant played, its length, the offset of its peak and its routes
        /// </summary>
        /// <param name="p">The parameters of the step</param>
        /// <returns>The description of the step</returns>
        private StepFace Fir(JsonObject p)
        {
            string taps = this._texts["signalPath.taps", this.NumberText(p["taps"], 0)];

            return new StepFace(
                Named(p, this._texts["elements.names.fir"]), $"{Text(p["impulse_name"])} · {taps}",
                [
                    new SignalPathFact(this._texts["signalPath.variant"], this._formats.Rate((uint)(Number(p["variant_rate_hz"]) ?? 0))),
                    new SignalPathFact(this._texts["signalPath.length"], taps),
                    new SignalPathFact(this._texts["signalPath.peakOffset"], this._texts["signalPath.samples", this.NumberText(p["peak_offset_samples"], 0)]),
                    new SignalPathFact(this._texts["signalPath.routes"], this.NumberText(p["routes"], 0)),
                ]);
        }

        /// <summary>
        /// A crossfeed: its preset, cutoff and level
        /// </summary>
        /// <param name="p">The parameters of the step</param>
        /// <returns>The description of the step</returns>
        private StepFace Crossfeed(JsonObject p)
        {
            string preset = this.Labelled("elements.presets.", p["preset"]);
            string cutoff = $"{this.NumberText(p["cutoff_hz"], 0)} Hz";
            string feed = $"{this.NumberText(p["feed_db"], 1)} dB";

            return new StepFace(
                Named(p, this._texts["elements.names.crossfeed"]), $"{preset} · {cutoff} · {feed}",
                [
                    new SignalPathFact(this._texts["signalPath.preset"], preset),
                    new SignalPathFact(this._texts["signalPath.cutoff"], cutoff),
                    new SignalPathFact(this._texts["signalPath.level"], feed),
                ]);
        }

        /// <summary>
        /// The dither: the bits it quantizes to and its kind
        /// </summary>
        /// <param name="p">The parameters of the step</param>
        /// <returns>The description of the step</returns>
        private StepFace Dither(JsonObject p)
        {
            JsonObject? dither = p["dither"] as JsonObject;
            string kind;

            switch (Text(dither?["kind"], string.Empty))
            {
                case "noise_shaping":
                    kind = this._texts["signalPath.noiseShaping", Text(dither?["filter"], string.Empty)].Value;
                    break;
                case "sloped_tpdf":
                    kind = this._texts["signalPath.slopedTpdf"].Value;
                    break;
                case "tpdf":
                    kind = "TPDF";
                    break;
                default:
                    kind = this._texts["signalPath.none"].Value;
                    break;
            }
            return new StepFace(this._texts["signalPath.dither"], $"{this._texts["formats.bits", this.NumberText(p["bits"], 0)]} · {kind}", []);
        }

        /// <summary>
        /// The write of SoX: what it carries, the rate and the sample. SoX writes whole bytes: a depth that is not one
        /// travels in the integers that hold it.
        /// </summary>
        /// <param name="step">The step</param>
        /// <returns>The description of the step</returns>
        private StepFace Write(SignalStep step)
        {
            double? bits = Number(step.Params["bits"]);
            List<string> parts;

            if (step.Output is StepFormat.Pcm pcm && bits is not null && bits.Value != pcm.Bits)
            {
                parts = new List<string> { this._formats.Rate(pcm.SampleRateHz), this._texts["formats.bitsInSlot", pcm.Bits, bits.Value] };
            }
            else
            {
                parts = this.FormatParts(step.Output, false);
            }
            parts.Insert(0, Carried(step.Output));
            return new StepFace(this._texts["signalPath.write"], string.Join(" · ", parts), []);
        }

        /// <summary>
        /// The modulator of DSD: its filter and rate, and its trellis when it has one
        /// </summary>
        /// <param name="step">The step</param>
        /// <returns>The description of the step</returns>
        private StepFace Modulate(SignalStep step)
        {
            JsonObject p = step.Params;
            List<SignalPathFact> details = new List<SignalPathFact>();
            string modulator;

            if (Text(p["kind"], string.Empty) == "sdm_vulkan")
            {
                modulator = this._texts["output.modulators.sdm_vulkan"].Value;
            }
            else if (Text(p["filter"], string.Empty) == "default")
            {
                modulator = this._texts["signalPath.defaultModulator"].Value;
            }
            else
            {
                modulator = Text(p["filter"]);
            }
            if (p["trellis"] is JsonObject trellis)
                details.Add(new SignalPathFact(this._texts["signalPath.trellis"], this._texts["signalPath.trellisValue", Text(trellis["order"]), Text(trellis["paths"]), Text(trellis["latency"])]));
            return new StepFace(this._texts["signalPath.modulate"], $"{modulator} · {this._formats.Rate(RateOf(step.Output))}", details);
        }

        /// <summary>
        /// The volume of the player: its control, then the level the device reports, in dB or in steps, with the
        /// silence of the device or of the player; otherwise the silence of the player, the gain or the mute
        /// </summary>
        /// <param name="p">The parameters of the step</param>
        /// <returns>The description of the step</returns>
        private StepFace Volume(JsonObject p)
        {
            JsonObject? device = p["device"] as JsonObject;
            bool muted = device?["muted"]?.GetValueKind() == JsonValueKind.True;
            bool hardwareSilence = Text(p["control"], string.Empty) == "hardware" && p["player_silence"]?.GetValueKind() == JsonValueKind.True;
            string unit = Text(device?["unit"], string.Empty);
            List<string> parts = new List<string> { this.Labelled("signalPath.volume.", p["control"]) };

            if (unit == "decibels")
            {
                double? left = Number(device!["left_centi_db"]);
                double? right = Number(device["right_centi_db"]);
                parts.Add(left == right ? this.Centi(left) : $"L {this.Centi(left)} · R {this.Centi(right)}");
            }
            else if (unit == "steps")
            {
                string left = Text(device!["left"]);
                string right = Text(device["right"]);
                parts.Add(left == right ? this._texts["signalPath.volumeSteps", left, Text(device["minimum"]), Text(device["maximum"])] : $"L {left} · R {right}");
            }
            else if (hardwareSilence)
            {
                parts.Add(this._texts["signalPath.playerSilence"]);
            }
            else if (p["gain_db"]?.GetValueKind() == JsonValueKind.Number)
            {
                parts.Add(this.SignedDb(Number(p["gain_db"]), 1));
            }
            else
            {
                bool silent = Number(p["left_q16_16"]) == 0 && Number(p["right_q16_16"]) == 0;
                parts.Add(Text(p["control"], string.Empty) != "hardware" && silent ? this._texts["signalPath.muted"] : MISSING);
            }
            // The level the device reports goes with the silence of the device or of the player
            if (unit == "decibels" || unit == "steps")
            {
                if (muted)
                {
                    parts.Add(this._texts["signalPath.muted"]);
                }
                else if (hardwareSilence)
                {
                    parts.Add(this._texts["signalPath.playerSilence"]);
                }
            }
            return new StepFace(this._texts["signalPath.volumeStep"], string.Join(" · ", parts), []);
        }

        /// <summary>
        /// The live values of a step: the buffer of the source, the queue of the transport, and the clipping, the
        /// exact count of each step, else SoX's running total on the step the output clipping goes to
        /// </summary>
        /// <param name="step">The step</param>
        /// <param name="index">The index of the step in the path</param>
        /// <param name="live">The measurements of the stream</param>
        /// <returns>The live values</returns>
        private List<SignalPathChip> LiveChips(SignalStep step, int index, SignalLive live)
        {
            List<SignalPathChip> chips = new List<SignalPathChip>();
            StepClip? exact = null;

            if (step.Kind == StepKind.Source)
                chips.Add(new SignalPathChip(this._texts["signalPath.bufferChip", $"{this._formats.Number(live.Front.HeldMs / 1000, 1)} s"]));
            if (step.Kind == StepKind.Transport)
                chips.Add(new SignalPathChip(this._texts["signalPath.queueChip", $"{this._formats.Number(live.OutputQueueMs)} ms"]));

            foreach (StepClip clip in live.Clips)
            {
                if (clip.Step == index)
                {
                    exact = clip;
                    break;
                }
            }
            if (exact is not null)
            {
                chips.Add(new SignalPathChip(this._texts["signalPath.clip", this._formats.Number(exact.Samples)], Danger: true));
            }
            else if (live.Chain is not null && live.Chain.ClipStep == index && live.Clips.Count == 0)
            {
                ChainLive chain = live.Chain;
                if (chain.Running && chain.Clipped > 0)
                {
                    chips.Add(new SignalPathChip(this._texts["signalPath.clipAbout", this._formats.Compact(chain.Clipped.Value)], Danger: true));
                }
                else if (chain.Running && chain.Clipped is null)
                {
                    chips.Add(new SignalPathChip(this._texts["signalPath.clipUnknown"]));
                }
                else
                {
                    chips.Add(new SignalPathChip(this._texts["signalPath.clip", "0"]));
                }
            }
            return chips;
        }

        /// <summary>
        /// The rate, the sample and, when asked, the channels of a format
        /// </summary>
        /// <param name="format">The format</param>
        /// <param name="withChannels">Whether the channels are among the parts</param>
        /// <returns>The parts, which the caller may extend</returns>
        private List<string> FormatParts(StepFormat format, bool withChannels)
        {
            List<string> parts = new List<string>();

            if (format is StepFormat.Dsd dsd)
            {
                parts.Add(this._formats.Rate(dsd.BitRateHz));
                parts.Add(this._texts["formats.megahertz", this._formats.Number(dsd.BitRateHz / 1e6, 1)]);
            }
            else if (format is StepFormat.Pcm pcm)
            {
                parts.Add(this._formats.Rate(pcm.SampleRateHz));
                if (pcm.SampleType == PcmSampleType.Float)
                {
                    parts.Add(this._texts["formats.float", pcm.Bits]);
                }
                else if (pcm.Bits > 0)
                {
                    parts.Add(this._texts["formats.bits", pcm.Bits]);
                }
            }
            else if (format is StepFormat.Opus opus)
            {
                parts.Add(this._formats.Rate(opus.SampleRateHz));
                parts.Add(this._texts["formats.kbps", opus.BitrateKbps]);
            }
            if (withChannels)
            {
                ushort channels = format switch
                {
                    StepFormat.Dsd bitstream => bitstream.Channels,
                    StepFormat.Opus encoded => encoded.Channels,
                    _ => ((StepFormat.Pcm)format).Channels,
                };
                parts.Add(this._texts["signalPath.channelCount", channels]);
            }
            return parts;
        }

        /// <summary>
        /// The rate of a format: the bit rate of DSD, the sample rate of PCM
        /// </summary>
        /// <param name="format">The format</param>
        /// <returns>The rate in Hz</returns>
        private static uint RateOf(StepFormat format)
        {
            return format is StepFormat.Dsd dsd ? dsd.BitRateHz : ((StepFormat.Pcm)format).SampleRateHz;
        }

        /// <summary>
        /// What a format carries: DSD, Opus or PCM
        /// </summary>
        /// <param name="format">The format</param>
        /// <returns>«DSD», «Opus» or «PCM»</returns>
        private static string Carried(StepFormat format)
        {
            return format switch
            {
                StepFormat.Dsd => "DSD",
                StepFormat.Opus => "Opus",
                _ => "PCM",
            };
        }

        /// <summary>
        /// A JSON value as text: a string as it is, anything else as JSON; <paramref name="missing"/> for none
        /// </summary>
        /// <param name="node">The value</param>
        /// <param name="missing">The text of a missing value</param>
        /// <returns>The text</returns>
        private static string Text(JsonNode? node, string missing = MISSING)
        {
            if (node is null)
                return missing;
            if (node is JsonValue value && value.GetValueKind() == JsonValueKind.String)
                return value.GetValue<string>();
            return node.ToJsonString();
        }

        /// <summary>
        /// A JSON number, or a string that holds one
        /// </summary>
        /// <param name="node">The value</param>
        /// <returns>The number; null for any other value</returns>
        private static double? Number(JsonNode? node)
        {
            if (node is not JsonValue value)
                return null;
            if (value.GetValueKind() == JsonValueKind.Number)
                return value.GetValue<double>();
            if (value.GetValueKind() == JsonValueKind.String
                && double.TryParse(value.GetValue<string>(), NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
                return parsed;
            return null;
        }

        /// <summary>
        /// A JSON number with at most <paramref name="digits"/> decimals; any other value as text
        /// </summary>
        /// <param name="node">The value</param>
        /// <param name="digits">The decimals at most</param>
        /// <returns>The text</returns>
        private string NumberText(JsonNode? node, int digits)
        {
            if (node is JsonValue value && value.GetValueKind() == JsonValueKind.Number)
                return this._formats.Number(value.GetValue<double>(), digits);
            return Text(node);
        }

        /// <summary>
        /// A gain in dB with its sign; «—» for none or for an infinite gain
        /// </summary>
        /// <param name="db">The gain</param>
        /// <param name="digits">The decimals at most</param>
        /// <returns>The text</returns>
        private string SignedDb(double? db, int digits)
        {
            string sign;

            if (db is null || !double.IsFinite(db.Value))
                return MISSING;

            sign = db.Value > 0 ? "+" : db.Value < 0 ? "−" : string.Empty;
            return $"{sign}{this._formats.Number(Math.Abs(db.Value), digits)} dB";
        }

        /// <summary>
        /// A level in hundredths of dB, with two decimals; minus infinity for none
        /// </summary>
        /// <param name="centi">The level in hundredths of dB</param>
        /// <returns>The text</returns>
        private string Centi(double? centi)
        {
            if (centi is null)
                return "−∞ dB";
            return this.SignedDb(centi.Value / 100, 2);
        }

        /// <summary>
        /// The label of a value under <paramref name="prefix"/>, or the value itself when it has none
        /// </summary>
        /// <param name="prefix">The prefix of the keys of the labels</param>
        /// <param name="node">The value</param>
        /// <returns>The label</returns>
        private string Labelled(string prefix, JsonNode? node)
        {
            string value = Text(node);
            LocalizedString label = this._texts[prefix + value];
            return label.ResourceNotFound ? value : label.Value;
        }

        /// <summary>
        /// The name of an element after the name of its kind
        /// </summary>
        /// <param name="p">The parameters of the element</param>
        /// <param name="kind">The name of its kind</param>
        /// <returns>The name</returns>
        private static string Named(JsonObject p, string kind)
        {
            string name = Text(p["name"], string.Empty);
            if (!string.IsNullOrEmpty(name) && p["name"]!.GetValueKind() == JsonValueKind.String)
                return $"{kind} · {name}";
            return kind;
        }

        /// <summary>
        /// The channels of an element: all, or L, R and the numbers of the others
        /// </summary>
        /// <param name="node">The channels</param>
        /// <returns>The text</returns>
        private string Channels(JsonNode? node)
        {
            List<string> channels = new List<string>();

            if (node is JsonValue value && value.GetValueKind() == JsonValueKind.String && value.GetValue<string>() == "all")
                return this._texts["signalPath.allChannels"];
            if (node is not JsonArray array)
                return MISSING;

            foreach (JsonNode? channel in array)
            {
                double? number = Number(channel);
                if (number == 1)
                {
                    channels.Add("L");
                }
                else if (number == 2)
                {
                    channels.Add("R");
                }
                else
                {
                    channels.Add(Text(channel));
                }
            }
            return string.Join(", ", channels);
        }

        #endregion

        #region Nested types

        /// <summary>
        /// What a step is, apart from its live values
        /// </summary>
        /// <param name="Title">The name of the step</param>
        /// <param name="Fact">The one-line fact of the step</param>
        /// <param name="Details">The parameters of the step, which its measurements follow</param>
        private sealed record StepFace(string Title, string Fact, List<SignalPathFact> Details);

        #endregion
    }

    #endregion
}
