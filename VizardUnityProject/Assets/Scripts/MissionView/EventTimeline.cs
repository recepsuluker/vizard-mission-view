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

namespace MissionView
{
    /// <summary>Time bar of the run with lanes for burns, eclipses and station passes. Replaces the time slider.</summary>
    public class EventTimeline
    {
        public const float Height = 108;
        private const float LeftEdge = 76, RightEdge = 16;
        private const int Ticks = 5;
        private readonly RectTransform root, track, burnLane, eclipseLane, passLane, playhead, hoverLine, tip;
        private readonly TextMeshProUGUI tipText, burnNote, eclipseNote, passNote;
        private readonly TextMeshProUGUI[] ticks = new TextMeshProUGUI[Ticks];
        private RunHistory history;
        private SpacecraftTrack craft;
        private List<PassEvent> passes;

        public EventTimeline(Transform parent, float bottom, Action<double> seek)
        {
            root = MissionTheme.Box("Timeline", parent, Vector2.zero, new Vector2(1, 0), new Vector2(0, bottom),
                new Vector2(0, bottom + Height));
            MissionTheme.Frame(root);
            MissionTheme.Label(LaneName("Burns name", 8), "Burns", 11, MissionTheme.Muted);
            MissionTheme.Label(LaneName("Eclipse name", 34), "Eclipse", 11, MissionTheme.Muted);
            MissionTheme.Label(LaneName("Pass name", 60), "Passes", 11, MissionTheme.Muted);

            track = MissionTheme.Box("Track", root, Vector2.zero, Vector2.one, new Vector2(LeftEdge, 22),
                new Vector2(-RightEdge, -8));
            MissionTheme.Paint(track, MissionTheme.Clear, true);
            burnLane = Lane("Burns", 0);
            eclipseLane = Lane("Eclipses", 26);
            passLane = Lane("Passes", 52);
            burnNote = Note(burnLane);
            eclipseNote = Note(eclipseLane);
            passNote = Note(passLane);
            hoverLine = Vertical("Hover", MissionTheme.Muted, ChartPanel.LineWidth);
            hoverLine.gameObject.SetActive(false);
            playhead = Vertical("Now", MissionTheme.Text, ChartPanel.LineWidth);

            for (int i = 0; i < Ticks; i++)
            {
                float x = i / (Ticks - 1f);
                RectTransform rect = MissionTheme.Box("Tick", root, Vector2.zero, new Vector2(1, 0),
                    new Vector2(LeftEdge, 1), new Vector2(-RightEdge, 21));
                rect = MissionTheme.Box("Label", rect, new Vector2(x, 0), new Vector2(x, 1), new Vector2(-50, 0),
                    new Vector2(50, 0));
                rect.pivot = new Vector2(x, 0.5f);
                rect.anchoredPosition = Vector2.zero;
                ticks[i] = MissionTheme.Label(rect, "", 11, MissionTheme.Muted,
                    i == 0 ? TextAlignmentOptions.MidlineLeft :
                    i == Ticks - 1 ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.Midline, true);
            }

            tip = MissionTheme.Box("Tip", track, Vector2.one, Vector2.one, Vector2.zero, Vector2.zero);
            tip.pivot = new Vector2(0.5f, 0);
            MissionTheme.Frame(tip);
            tip.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
            tipText = MissionTheme.Label(MissionTheme.Fill("Text", tip), "", 11, MissionTheme.Text,
                TextAlignmentOptions.Midline, true);
            tip.gameObject.SetActive(false);

            PlotPointer pointer = track.gameObject.AddComponent<PlotPointer>();
            pointer.Hovered = Hover;
            pointer.Left = Leave;
            pointer.Picked = fraction =>
            {
                if (history != null)
                {
                    seek(TimeAt(fraction));
                }
            };
            Message("Reading the recording...");
        }

        private RectTransform LaneName(string name, float top)
        {
            return MissionTheme.Box(name, root, new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -top - 22),
                new Vector2(LeftEdge, -top));
        }

        private RectTransform Lane(string name, float top)
        {
            RectTransform lane = MissionTheme.Row(name + " lane", track, top, 22);
            MissionTheme.Paint(lane, MissionTheme.Fade(MissionTheme.Line, 0.6f));
            return MissionTheme.Fill(name, lane);
        }

        private static TextMeshProUGUI Note(RectTransform lane)
        {
            return MissionTheme.Label(MissionTheme.Box("Note", lane.parent, Vector2.zero, Vector2.one,
                new Vector2(8, 0), Vector2.zero), "", 11, MissionTheme.Muted);
        }

        private RectTransform Vertical(string name, Color color, float width)
        {
            RectTransform rect = MissionTheme.Box(name, track, Vector2.zero, new Vector2(0, 1),
                new Vector2(-width / 2, 0), new Vector2(width / 2, 0));
            MissionTheme.Paint(rect, color);
            return rect;
        }

        private double TimeAt(float fraction)
        {
            return history.StartTime + fraction * (history.EndTime - history.StartTime);
        }

        /// <summary>Shows a message instead of the events.</summary>
        public void Message(string text)
        {
            burnNote.text = text;
            eclipseNote.text = passNote.text = "";
        }

        public void Show(RunHistory newHistory, SpacecraftTrack newCraft, List<PassEvent> newPasses)
        {
            history = newHistory;
            craft = newCraft;
            passes = newPasses;
            EventMarks.Clear(burnLane);
            EventMarks.Clear(eclipseLane);
            EventMarks.Clear(passLane);
            burnNote.text = craft.Burns.Count == 0 ? "No burns found in this run" : "";
            eclipseNote.text = craft.Eclipses.Count > 0 ? "" :
                history.SunKnown ? "No eclipse in this run" : "Not known: the recording has no Sun position";

            foreach (TimeSpanEvent span in craft.Eclipses)
            {
                EventMarks.Band(eclipseLane, history, span.Start, span.End,
                    MissionTheme.Fade(MissionTheme.Eclipse, 0.75f), 1);
            }

            passNote.text = passes.Count > 0 ? "" :
                history.Stations.Count == 0 ? "No ground stations" : "No passes in this run";
            foreach (PassEvent pass in passes)
            {
                EventMarks.Band(passLane, history, pass.Start, pass.End, MissionTheme.Fade(MissionTheme.Pass, 0.55f), 1);
            }

            float width = Mathf.Max(track.rect.width, 1);
            float free = 0; // Where the next label can start
            for (int i = 0; i < craft.Burns.Count; i++)
            {
                BurnEvent burn = craft.Burns[i];
                EventMarks.Band(burnLane, history, burn.Start, burn.End, MissionTheme.Burn, 3);
                string text = $"{burn.Name} · {Size(burn)}";
                float start = EventMarks.Fraction(history, burn.Start) * width;
                float end = EventMarks.Fraction(history, burn.End) * width + 3;
                float next = i + 1 < craft.Burns.Count
                    ? EventMarks.Fraction(history, craft.Burns[i + 1].Start) * width
                    : width;
                float length = text.Length * 6.4f + 10;
                bool right = end + length <= next;
                if (right || start - length >= free)
                {
                    float x = right ? end + 6 : start - 6;
                    RectTransform rect = MissionTheme.Box("Name", burnLane, Vector2.zero, new Vector2(0, 1),
                        new Vector2(right ? x : x - length, 0), new Vector2(right ? x + length : x, 0));
                    MissionTheme.Label(rect, text, 11, MissionTheme.Text,
                        right ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.MidlineRight);
                    free = right ? end + length : end;
                }
                else
                {
                    free = end;
                }
            }

            for (int i = 0; i < Ticks; i++)
            {
                ticks[i].text = MissionTheme.Clock(TimeAt(i / (Ticks - 1f)));
            }
        }

        private static string Size(BurnEvent burn)
        {
            return MissionTheme.Number(burn.DeltaV, burn.DeltaV >= 1 ? "0.0" : "0.00") + " m/s";
        }

        public void SetTime(float fraction)
        {
            ChartPanel.MoveTo(playhead, fraction);
        }

        private void Hover(float fraction)
        {
            if (history == null)
            {
                return;
            }

            double time = TimeAt(fraction);
            float width = Mathf.Max(track.rect.width, 1);
            string text = MissionTheme.Clock(time);
            float closest = 6; // [px]
            foreach (BurnEvent burn in craft.Burns)
            {
                float start = EventMarks.Fraction(history, burn.Start), end = EventMarks.Fraction(history, burn.End);
                float distance = Mathf.Max(start - fraction, fraction - end, 0) * width;
                if (distance < closest)
                {
                    closest = distance;
                    string duration = burn.End > burn.Start ? $" for {MissionTheme.Clock(burn.End - burn.Start)}" : "";
                    text = $"{burn.Name}: {Size(burn)} at {MissionTheme.Clock(burn.Start)}{duration}, " +
                           (burn.Reported ? "reported by the script" : "found from the change in velocity");
                }
            }

            foreach (PassEvent pass in passes)
            {
                if (closest >= 6 && time >= pass.Start && time <= pass.End)
                {
                    text += $"   {pass.Station.Name}, max {MissionTheme.Number(pass.MaxElevation, "0.0")}°";
                }
            }

            hoverLine.gameObject.SetActive(true);
            ChartPanel.MoveTo(hoverLine, fraction);
            tip.gameObject.SetActive(true);
            tipText.text = text;
            float half = (tipText.GetPreferredValues(text).x + 20) / 2;
            tip.sizeDelta = new Vector2(half * 2, 22);
            // Keep the tip inside the track; its anchor is the upper right corner
            float x = Mathf.Clamp(fraction * width, Mathf.Min(half, width / 2), Mathf.Max(width - half, width / 2));
            tip.anchoredPosition = new Vector2(x - width, 12);
        }

        private void Leave()
        {
            hoverLine.gameObject.SetActive(false);
            tip.gameObject.SetActive(false);
        }
    }
}
