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
    /// <summary>Table of the burns of one spacecraft with their components and the propellant.</summary>
    public class DeltaVView
    {
        private readonly RectTransform root;
        private readonly TextMeshProUGUI total, note;
        private readonly DataTable table;
        private readonly Action<double> seek;

        public DeltaVView(RectTransform area, Action<double> seek)
        {
            root = area;
            this.seek = seek;
            MissionTheme.Frame(root, true);
            MissionTheme.Heading(root, "DELTA-V", 10);
            total = MissionTheme.Label(MissionTheme.Row("Total", root, 28, 30, 12, 12), "", 20, MissionTheme.Text,
                TextAlignmentOptions.MidlineLeft, true);
            note = MissionTheme.Label(MissionTheme.Row("Note", root, 60, 18, 12, 12), "", 11, MissionTheme.Muted);
            RectTransform rows = MissionTheme.Box("Table", root, Vector2.zero, Vector2.one, new Vector2(0, 4),
                new Vector2(0, -90));
            table = new DataTable(rows, new[]
            {
                "Burn", "Start", "Duration", "Delta-V, m/s", "Prograde", "Radial", "Normal", "Propellant, kg", "Source"
            }, new[] {1.3f, 1, 0.9f, 1.1f, 0.9f, 0.8f, 0.8f, 1.2f, 1});
        }

        public bool Visible
        {
            set => root.gameObject.SetActive(value);
        }

        public void Show(SpacecraftTrack track)
        {
            double speed = 0, propellant = 0;
            bool found = false, allPropellant = track.Burns.Count > 0;
            List<DataTable.Row> rows = new List<DataTable.Row>();
            foreach (BurnEvent burn in track.Burns)
            {
                speed += burn.DeltaV;
                propellant += burn.PropellantKg;
                allPropellant &= !double.IsNaN(burn.PropellantKg);
                found |= !burn.Reported;
                double start = burn.Start;
                rows.Add(new DataTable.Row
                {
                    Cells = new[]
                    {
                        burn.Name, MissionTheme.Clock(burn.Start),
                        burn.End > burn.Start ? MissionTheme.Clock(burn.End - burn.Start) : "impulse",
                        MissionTheme.Number(burn.DeltaV, "0.00"), Part(burn.Direction?.X), Part(burn.Direction?.Y),
                        Part(burn.Direction?.Z), MissionTheme.Number(burn.PropellantKg, "0.0"),
                        burn.Reported ? "script" : "velocity"
                    },
                    Mark = MissionTheme.Burn,
                    Clicked = () => seek(start)
                });
            }

            total.text = MissionTheme.Number(speed, "0.0") + " m/s" +
                         (allPropellant ? "  " + MissionTheme.Number(propellant, "0.0") + " kg" : "");
            note.text = track.Burns.Count == 0 ? "" :
                found ? "Found from the change in velocity. Propellant needs the mass and the specific impulse from the script." :
                "Reported by the script";
            table.Show(rows, "No burns found in this run");
        }

        private static string Part(double? value)
        {
            // Avoids "-0.0"
            return value.HasValue ? MissionTheme.Number(Math.Abs(value.Value) < 0.05 ? 0 : value.Value, "0.0") : "-";
        }
    }
}
