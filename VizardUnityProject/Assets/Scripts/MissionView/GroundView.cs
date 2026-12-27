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
using System.Globalization;
using System.IO;
using System.Text;
using TMPro;
using UnityEngine;

namespace MissionView
{
    /// <summary>Flat map with the ground track and the stations, above a table of passes and eclipses.</summary>
    public class GroundView
    {
        private const float HeaderHeight = 30, TableTitle = 32;
        private readonly RectTransform root, map, tableArea;
        private readonly TrackMap trackMap;
        private readonly TextMeshProUGUI warning, maskText, exportText;
        private readonly DataTable table;
        private readonly Action<double> seek;
        private readonly Action<double> setMask;

        private RunHistory history;
        private SpacecraftTrack track;
        private List<PassEvent> passes;
        private double mask;
        private Vector2 fittedSize;

        public GroundView(RectTransform area, Action<double> seek, Action<double> setMask)
        {
            root = area;
            this.seek = seek;
            this.setMask = setMask;
            MissionTheme.Frame(root, true);
            MissionTheme.Heading(root, "GROUND TRACK", 8);
            warning = MissionTheme.Label(MissionTheme.Row("Warning", root, 7, 18, 130, 12), "", 11, MissionTheme.Burn,
                TextAlignmentOptions.MidlineRight);

            map = MissionTheme.Box("Map", root, new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, Vector2.zero);
            map.pivot = new Vector2(0.5f, 1);
            map.anchoredPosition = new Vector2(0, -HeaderHeight);
            trackMap = new TrackMap(map, false);

            tableArea = MissionTheme.Box("Events", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            MissionTheme.Paint(MissionTheme.Row("Rule", tableArea, 0, 1), MissionTheme.Line);
            MissionTheme.Heading(tableArea, "PASSES AND ECLIPSES", 9);
            RectTransform tools = MissionTheme.Box("Tools", tableArea, Vector2.one, Vector2.one, new Vector2(-390, -30),
                new Vector2(-8, -4));
            maskText = MissionTheme.Label(MissionTheme.Box("Mask", tools, Vector2.zero, new Vector2(0, 1), Vector2.zero,
                new Vector2(180, 0)), "", 11, MissionTheme.Text, TextAlignmentOptions.MidlineRight);
            Button(tools, "-", 186, 26, () => this.setMask(Math.Max(0, mask - 5)));
            Button(tools, "+", 214, 26, () => this.setMask(Math.Min(85, mask + 5)));
            Button(tools, "Export CSV", 262, 118, Export);
            exportText = MissionTheme.Label(MissionTheme.Row("Export note", tableArea, 9, 16, 170, 398), "", 11,
                MissionTheme.Muted);
            RectTransform rows = MissionTheme.Box("Table", tableArea, Vector2.zero, Vector2.one, new Vector2(0, 4),
                new Vector2(0, -TableTitle));
            table = new DataTable(rows, new[] {"Event", "Start", "End", "Duration", "Max elevation"},
                new[] {1.6f, 1, 1, 1, 1});
        }

        private static void Button(Transform parent, string text, float left, float width, Action clicked)
        {
            RectTransform frame = MissionTheme.Box(text, parent, Vector2.zero, new Vector2(0, 1), new Vector2(left, 2),
                new Vector2(left + width, -2));
            MissionTheme.Frame(frame, true);
            ClickRow.Create(MissionTheme.Box("Row", frame, Vector2.zero, Vector2.one, Vector2.one, -Vector2.one), text,
                clicked, false).Center();
        }

        public bool Visible
        {
            get => root.gameObject.activeSelf;
            set
            {
                root.gameObject.SetActive(value);
                trackMap.Redraw();
            }
        }

        public void Show(RunHistory newHistory, SpacecraftTrack newTrack, List<PassEvent> newPasses, double newMask,
            Texture surface)
        {
            history = newHistory;
            track = newTrack;
            passes = newPasses;
            mask = newMask;
            trackMap.Show(history, track, mask, surface);
            maskText.text = $"Elevation mask {MissionTheme.Number(mask, "0")}°";
            exportText.text = "";
            warning.text = track.Body == null ? "The recording has no celestial body" :
                history.Turns(track) ? "" : $"{MissionTheme.Capital(track.Body.Name)} does not rotate in this recording: places and passes are not those of a real date";
            ShowTable();
        }

        /// <summary>Moves the map to a frame.</summary>
        public void SetFrame(int index)
        {
            FitMap();
            if (Visible)
            {
                trackMap.SetFrame(index);
            }
        }

        private void FitMap()
        {
            Vector2 size = root.rect.size;
            if (size == fittedSize || size.x <= 0)
            {
                return;
            }

            fittedSize = size;
            float width = Mathf.Min(size.x - 24, (size.y - HeaderHeight - 8) * 0.7f * 2);
            map.sizeDelta = new Vector2(width, width / 2);
            tableArea.offsetMax = new Vector2(0, -HeaderHeight - width / 2 - 10);
        }

        private void ShowTable()
        {
            List<KeyValuePair<double, DataTable.Row>> rows = new List<KeyValuePair<double, DataTable.Row>>();
            foreach (TimeSpanEvent span in track.Eclipses)
            {
                rows.Add(Row("Eclipse", span.Start, span.End, "-", MissionTheme.Eclipse,
                    span.Start <= history.StartTime, span.End >= history.EndTime));
            }

            foreach (PassEvent pass in passes)
            {
                rows.Add(Row(pass.Station.Name, pass.Start, pass.End,
                    MissionTheme.Number(pass.MaxElevation, "0.0") + "°", MissionTheme.Pass, pass.OpenStart, pass.OpenEnd));
            }

            rows.Sort((a, b) => a.Key.CompareTo(b.Key));
            table.Show(rows.ConvertAll(item => item.Value),
                history.SunKnown ? "No passes and no eclipses in this run" : "No passes. Eclipses are not known without a Sun position");
        }

        private KeyValuePair<double, DataTable.Row> Row(string name, double start, double end, string elevation,
            Color color, bool openStart, bool openEnd)
        {
            return new KeyValuePair<double, DataTable.Row>(start, new DataTable.Row
            {
                // An event that the run cuts off lasted longer than what was recorded
                Cells = new[]
                {
                    name, (openStart ? "before " : "") + MissionTheme.Clock(start),
                    (openEnd ? "after " : "") + MissionTheme.Clock(end),
                    (openStart || openEnd ? "over " : "") + MissionTheme.Clock(end - start), elevation
                },
                Mark = color,
                Clicked = () => seek(start)
            });
        }

        private void Export()
        {
            if (history == null)
            {
                return;
            }

            StringBuilder text = new StringBuilder("event,start_s,end_s,duration_s,max_elevation_deg,cut_by_run\r\n");
            foreach (TimeSpanEvent span in track.Eclipses)
            {
                Append(text, "Eclipse", span.Start, span.End, "",
                    span.Start <= history.StartTime || span.End >= history.EndTime);
            }

            foreach (PassEvent pass in passes)
            {
                Append(text, pass.Station.Name, pass.Start, pass.End,
                    pass.MaxElevation.ToString("0.###", CultureInfo.InvariantCulture), pass.OpenStart || pass.OpenEnd);
            }

            try
            {
                string path = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(DataManager.FilePath)) ?? "",
                    "passes-and-eclipses.csv");
                File.WriteAllText(path, text.ToString(), new UTF8Encoding(true)); // The mark lets Excel read "Würzburg"
                exportText.text = "Saved next to the recording";
                Debug.Log("Mission View saved " + path);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                                          error is ArgumentException)
            {
                exportText.text = "Not saved: " + error.Message;
            }
        }

        private static void Append(StringBuilder text, string name, double start, double end, string elevation, bool cut)
        {
            text.Append('"').Append(name.Replace("\"", "\"\"")).Append("\",")
                .Append(start.ToString("0.###", CultureInfo.InvariantCulture)).Append(',')
                .Append(end.ToString("0.###", CultureInfo.InvariantCulture)).Append(',')
                .Append((end - start).ToString("0.###", CultureInfo.InvariantCulture)).Append(',')
                .Append(elevation).Append(',').Append(cut ? "yes" : "no").Append("\r\n");
        }
    }
}
