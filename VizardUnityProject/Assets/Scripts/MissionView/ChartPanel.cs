/*
 ISC License

 Copyright (c) 2026, Recep Suluker

 Permission to use, copy, modify, and/or distribute this software for any
 purpose with or without fee is hereby granted, provided that the above
 copyright notice and this permission notice appear in all copies.

 THE SOFTWARE IS PROVIDED "AS IS" AND THE AUTHOR DISCLAIMS ALL WARRANTIES
 WITH REGARD TO THIS SOFTWARE INCLUDING ALL IMPLIED WARRANTIES OF
 MERCHANTABILITY AND FITNESS. IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR
 ANY SPECIAL, DIRECT, INDIRECT, OR CONSEQUENTIAL DAMAGES OR ANY DAMAGES
 WHATSOEVER RESULTING FROM LOSS OF USE, DATA OR PROFITS, WHETHER IN AN
 ACTION OF CONTRACT, NEGLIGENCE OR OTHER TORTIOUS ACTION, ARISING OUT OF
 OR IN CONNECTION WITH THE USE OR PERFORMANCE OF THIS SOFTWARE.

 */
using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MissionView
{
    /// <summary>One chart of one or more values over the run, with the eclipses, the burns and the current time.</summary>
    public class ChartPanel
    {
        public const float Height = 114;
        public const float LineWidth = 2; // Thinner lines can fall between two pixels in a small window
        private readonly string unit, format;
        private readonly TextMeshProUGUI reading;
        private readonly RectTransform plot, marks, playhead, crosshair;
        private readonly LineGraphic[] lines;
        private RunHistory history;
        private List<float>[] series;
        private string range = "";

        public ChartPanel(Transform parent, float top, string title, string unit, string format, Color color,
            Action<double> seek)
            : this(MissionTheme.Row(title + " chart", parent, top, Height), title, unit, format, new[] {color}, null, seek)
        {
        }

        /// <param name="names">Name of every line, or null for a single line that the title names</param>
        public ChartPanel(RectTransform area, string title, string unit, string format, Color[] colors, string[] names,
            Action<double> seek)
        {
            this.unit = unit;
            this.format = format;
            MissionTheme.Paint(MissionTheme.Row("Rule", area, 0, 1), MissionTheme.Line);
            if (names == null)
            {
                Key(area, 12, colors[0]);
                MissionTheme.Heading(area, title, 10, 28);
            }
            else
            {
                MissionTheme.Heading(area, title, 10);
                float left = 24 + 8.6f * title.Length;
                for (int i = 0; i < names.Length; i++)
                {
                    Key(area, left, colors[i]);
                    MissionTheme.Label(MissionTheme.Box("Name", area, new Vector2(0, 1), new Vector2(0, 1),
                        new Vector2(left + 15, -27), new Vector2(left + 50, -9)), names[i], 11, MissionTheme.Muted);
                    left += 26 + 7 * names[i].Length;
                }
            }

            reading = MissionTheme.Label(MissionTheme.Row("Reading", area, 10, 16, names == null ? 90 : 250, 12), "", 11, MissionTheme.Text,
                TextAlignmentOptions.MidlineRight, true);

            plot = MissionTheme.Box("Plot", area, Vector2.zero, Vector2.one, new Vector2(12, 10), new Vector2(-12, -34));
            MissionTheme.Paint(plot, MissionTheme.Clear, true);
            marks = MissionTheme.Fill("Events", plot);
            MissionTheme.Paint(MissionTheme.Box("Upper", plot, new Vector2(0, 1), Vector2.one, new Vector2(0, -1),
                Vector2.zero), MissionTheme.Line);
            MissionTheme.Paint(MissionTheme.Box("Lower", plot, Vector2.zero, new Vector2(1, 0), Vector2.zero,
                new Vector2(0, 1)), MissionTheme.Line);
            lines = new LineGraphic[colors.Length];
            for (int i = 0; i < colors.Length; i++)
            {
                RectTransform lineRect = MissionTheme.Box("Line", plot, Vector2.zero, Vector2.one, new Vector2(0, 4),
                    new Vector2(0, -4));
                lines[i] = lineRect.gameObject.AddComponent<LineGraphic>();
                lines[i].color = colors[i];
                lines[i].raycastTarget = false;
            }

            playhead = Vertical("Now", MissionTheme.Text);
            crosshair = Vertical("Crosshair", MissionTheme.Muted);
            crosshair.gameObject.SetActive(false);

            PlotPointer pointer = plot.gameObject.AddComponent<PlotPointer>();
            pointer.Hovered = Hover;
            pointer.Left = Leave;
            pointer.Picked = fraction =>
            {
                if (history != null)
                {
                    seek(history.StartTime + fraction * (history.EndTime - history.StartTime));
                }
            };
        }

        private static void Key(Transform area, float left, Color color)
        {
            MissionTheme.Paint(MissionTheme.Box("Key", area, new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(left, -19), new Vector2(left + 10, -17)), color);
        }

        private RectTransform Vertical(string name, Color color)
        {
            RectTransform rect = MissionTheme.Box(name, plot, Vector2.zero, new Vector2(0, 1), Vector2.zero,
                new Vector2(LineWidth, 0));
            MissionTheme.Paint(rect, color);
            return rect;
        }

        public void Show(RunHistory newHistory, SpacecraftTrack track, params List<float>[] newSeries)
        {
            history = newHistory;
            series = newSeries;
            EventMarks.Draw(marks, history, track);

            float low = float.MaxValue, high = float.MinValue;
            foreach (List<float> values in series)
            {
                foreach (float value in values)
                {
                    if (!float.IsNaN(value))
                    {
                        low = Mathf.Min(low, value);
                        high = Mathf.Max(high, value);
                    }
                }
            }

            if (high < low)
            {
                range = "no data";
                foreach (LineGraphic line in lines)
                {
                    line.Show(null, null, 0, 0);
                }
            }
            else
            {
                string lowText = MissionTheme.Number(low, format), highText = MissionTheme.Number(high, format);
                range = lowText == highText ? $"{lowText} {unit}" : $"{lowText} - {highText} {unit}";
                // A constant value is a flat line in the middle, not magnified rounding noise
                float least = Mathf.Max(Mathf.Abs(high) * 1e-5f, 1e-6f);
                if (high - low < least)
                {
                    float middle = (low + high) / 2;
                    low = middle - least;
                    high = middle + least;
                }

                for (int i = 0; i < lines.Length; i++)
                {
                    lines[i].Show(history, series[i], low, high);
                }
            }

            reading.text = range;
        }

        public void SetTime(float fraction)
        {
            MoveTo(playhead, fraction);
        }

        public static void MoveTo(RectTransform rect, float fraction)
        {
            rect.anchorMin = new Vector2(fraction, rect.anchorMin.y);
            rect.anchorMax = new Vector2(fraction, rect.anchorMax.y);
        }

        private void Hover(float fraction)
        {
            if (history == null || series == null || series[0].Count == 0)
            {
                return;
            }

            double time = history.StartTime + fraction * (history.EndTime - history.StartTime);
            int index = Mathf.Min(history.NearestIndex(time), series[0].Count - 1);
            crosshair.gameObject.SetActive(true);
            MoveTo(crosshair, fraction);
            string text = MissionTheme.Clock(history.Times[index]) + " ";
            foreach (List<float> values in series)
            {
                text += " " + MissionTheme.Number(values[index], format);
            }

            reading.text = $"{text} {unit}";
        }

        private void Leave()
        {
            crosshair.gameObject.SetActive(false);
            reading.text = range;
        }
    }

    /// <summary>Eclipse bands and burn lines behind a chart.</summary>
    public static class EventMarks
    {
        public static void Draw(RectTransform parent, RunHistory history, SpacecraftTrack track)
        {
            Clear(parent);
            foreach (TimeSpanEvent span in track.Eclipses)
            {
                Band(parent, history, span.Start, span.End, MissionTheme.Fade(MissionTheme.Eclipse, 0.22f), 0);
            }

            foreach (BurnEvent burn in track.Burns)
            {
                Band(parent, history, burn.Start, burn.End, MissionTheme.Fade(MissionTheme.Burn, 0.8f),
                    ChartPanel.LineWidth);
            }
        }

        public static void Clear(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.Destroy(parent.GetChild(i).gameObject);
            }
        }

        public static RectTransform Band(Transform parent, RunHistory history, double start, double end, Color color,
            float leastWidth)
        {
            RectTransform rect = MissionTheme.Box("Event", parent, new Vector2(Fraction(history, start), 0),
                new Vector2(Fraction(history, end), 1), Vector2.zero, new Vector2(leastWidth, 0));
            MissionTheme.Paint(rect, color);
            return rect;
        }

        public static float Fraction(RunHistory history, double time)
        {
            double length = history.EndTime - history.StartTime;
            return length > 0 ? Mathf.Clamp01((float) ((time - history.StartTime) / length)) : 0;
        }
    }
}
